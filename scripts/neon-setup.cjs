// Prepares a Neon Free project for the hosted QueryMind demo. Run from the repository root after scripts/setup.ps1:
//   $env:NEON_OWNER_URL = '<direct (non-pooled) connection string of the project owner, e.g. neondb_owner>'
//   node scripts/neon-setup.cjs
// Creates the least-privilege LOGIN roles qm_app, qm_reader and qm_writer (SQL-created roles are not members of
// neon_superuser), the querymind_app and querymind_demo databases, pgvector and the commerce demo, applies the EF
// migrations and vector.sql as qm_app, and writes the three runtime connection strings to .local/neon.env.
// Passwords are generated once into .local/neon.json and reused, so the script is safe to run again.
// The owner credential is used only here; it never goes into a runtime connection string.
const fs = require('node:fs')
const path = require('node:path')
const crypto = require('node:crypto')
const { spawnSync } = require('node:child_process')
const root = path.resolve(__dirname, '..')
const local = path.join(root, '.local')
const { Client } = require(path.join(local, 'node_modules/pg'))

const ownerUrl = process.env.NEON_OWNER_URL
if (!ownerUrl) throw Error('Set NEON_OWNER_URL to the owner connection string from the Neon console.')
const owner = new URL(ownerUrl)
// The pooler runs in transaction mode; setup and the API use the direct endpoint.
const host = owner.hostname.replace('-pooler.', '.')
if (host !== owner.hostname) console.log('Using the direct endpoint instead of the pooler.')
if (!host.endsWith('.neon.tech')) throw Error('NEON_OWNER_URL does not point at a Neon endpoint.')
const port = Number(owner.port || 5432)

const secretsFile = path.join(local, 'neon.json')
const secrets = fs.existsSync(secretsFile) ? JSON.parse(fs.readFileSync(secretsFile, 'utf8')) : {}
for (const role of ['app', 'reader', 'writer']) secrets[role] ??= crypto.randomBytes(32).toString('hex')
fs.writeFileSync(secretsFile, JSON.stringify(secrets), { mode: 0o600 })

async function connect(database, user = decodeURIComponent(owner.username), password = decodeURIComponent(owner.password)) {
  const client = new Client({ host, port, database, user, password, ssl: { rejectUnauthorized: true, servername: host } })
  await client.connect()
  return client
}
const sql = name => fs.readFileSync(path.join(root, 'infrastructure/database', name), 'utf8')
const npgsql = (database, user, password) =>
  `Host=${host};Port=${port};Database=${database};Username=${user};Password=${password};SSL Mode=VerifyFull;Maximum Pool Size=5;Connection Idle Lifetime=60`

async function main() {
  const admin = await connect(decodeURIComponent(owner.pathname.slice(1)) || 'neondb')
  try {
    const roles = {
      qm_app: ['LOGIN', secrets.app],
      qm_reader: ['LOGIN', secrets.reader],
      qm_writer: ['LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT', secrets.writer],
    }
    for (const [name, [options, password]] of Object.entries(roles)) {
      const exists = (await admin.query('SELECT 1 FROM pg_roles WHERE rolname=$1', [name])).rowCount > 0
      // Attributes such as NOSUPERUSER may only be restated by a superuser, so an existing role only gets its password.
      await admin.query(`${exists ? 'ALTER' : 'CREATE'} ROLE ${name} ${exists ? 'LOGIN' : options} PASSWORD ${admin.escapeLiteral(password)}`)
    }
    // Ownership changes below need SET ROLE on these roles; the creator holds ADMIN on them.
    await admin.query('GRANT qm_app, qm_writer TO CURRENT_USER')
    for (const [database, ownerRole] of [['querymind_app', 'qm_app'], ['querymind_demo', null]]) {
      if ((await admin.query('SELECT 1 FROM pg_database WHERE datname=$1', [database])).rowCount === 0)
        await admin.query(`CREATE DATABASE ${database}${ownerRole ? ' OWNER ' + ownerRole : ''}`)
    }
    await admin.query('REVOKE ALL ON DATABASE querymind_app FROM PUBLIC')
  } finally { await admin.end() }

  const app = await connect('querymind_app')
  try { await app.query('CREATE EXTENSION IF NOT EXISTS vector') } finally { await app.end() }

  const demo = await connect('querymind_demo')
  try {
    await demo.query(sql('demo.sql'))
    await demo.query(sql('writer.sql'))
  } finally { await demo.end() }
  console.log('Roles, databases and the commerce demo are ready.')

  const appConnection = npgsql('querymind_app', 'qm_app', secrets.app)
  const env = { ...process.env, APP_DATABASE_CONNECTION_STRING: appConnection }
  delete env.NEON_OWNER_URL
  for (const args of [['tool', 'restore'], ['tool', 'run', 'dotnet-ef', 'database', 'update', '--project', 'src/QueryMind.Api']]) {
    const result = spawnSync('dotnet', args, { cwd: root, env, stdio: 'inherit', windowsHide: true })
    if (result.status !== 0) throw Error('dotnet ' + args.join(' ') + ' failed')
  }
  const vector = await connect('querymind_app', 'qm_app', secrets.app)
  try { await vector.query(sql('vector.sql')) } finally { await vector.end() }

  const output = path.join(local, 'neon.env')
  fs.writeFileSync(output, [
    'APP_DATABASE_CONNECTION_STRING=' + appConnection,
    'DEMO_DATABASE_CONNECTION_STRING=' + npgsql('querymind_demo', 'qm_reader', secrets.reader),
    'DEMO_WRITER_DATABASE_CONNECTION_STRING=' + npgsql('querymind_demo', 'qm_writer', secrets.writer),
    '',
  ].join('\n'), { mode: 0o600 })
  console.log('Migrations applied. Runtime connection strings written to ' + output + ' (copy them into Northflank secrets).')
}
main().catch(error => { console.error(error.message); process.exit(1) })
