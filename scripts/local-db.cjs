// Windows development database, bound exclusively to loopback.
const fs = require('node:fs')
const path = require('node:path')
const crypto = require('node:crypto')
const { spawnSync } = require('node:child_process')
const root = path.resolve(__dirname, '..')
const local = path.join(root,'.local')
const {Client} = require(path.join(local,'node_modules/pg'))
const bin = path.join(local,'node_modules/@embedded-postgres/windows-x64/native/bin')
const data = path.join(local,'data')
const config = path.join(local,'postgres.json')
function run(name,args, optional=false) {
  const result=spawnSync(path.join(bin,name+'.exe'),args,{stdio:'inherit',windowsHide:true})
  if(result.status && !optional) throw Error(name+' failed')
  return result.status
}
async function main(){
  if(!fs.existsSync(config)) fs.writeFileSync(config,JSON.stringify({admin:crypto.randomBytes(32).toString('hex'), reader:crypto.randomBytes(32).toString('hex')}),{flag:'wx'})
  const secrets=JSON.parse(fs.readFileSync(config))
  if(!secrets.writer){
    secrets.writer=crypto.randomBytes(32).toString('hex')
    fs.writeFileSync(config,JSON.stringify(secrets))
  }
  if(!secrets.app){
    secrets.app=crypto.randomBytes(32).toString('hex')
    fs.writeFileSync(config,JSON.stringify(secrets))
  }
  if(!fs.existsSync(path.join(data,'PG_VERSION'))){
    const pwfile=path.join(local,'init-password')
    fs.writeFileSync(pwfile,secrets.admin)
    try {run('initdb',['-D',data,'-U','qm_admin','--auth=scram-sha-256','--encoding=UTF8','--locale=C','--pwfile='+pwfile])}
    finally {fs.unlinkSync(pwfile)}
  }
  if(run('pg_ctl',['status','-D',data],true)!==0) run('pg_ctl',['start','-D',data,'-l',path.join(local,'postgres.log'),'-o','-h 127.0.0.1 -p 55432','-w'])
  async function connect(database){
    const db=new Client({host:'127.0.0.1',port:55432,user:'qm_admin',password:secrets.admin,database})
    await db.connect()
    return db
  }
  const admin=await connect('postgres')
  try{
    if(!(await admin.query("select 1 from pg_roles where rolname='qm_app'")).rowCount)
      await admin.query("create role qm_app login password '"+secrets.app+"'")
    if(!(await admin.query("select 1 from pg_roles where rolname='qm_reader'")).rowCount)
      await admin.query("create role qm_reader login password '"+secrets.reader+"'")
    // qm_writer runs only user-approved SQL; it owns the commerce schema and nothing else.
    if(!(await admin.query("select 1 from pg_roles where rolname='qm_writer'")).rowCount)
      await admin.query("create role qm_writer login nosuperuser nocreatedb nocreaterole noinherit password '"+secrets.writer+"'")
    for(const name of ['querymind_app','querymind_demo']){
      if(!(await admin.query('select 1 from pg_database where datname=$1',[name])).rowCount) await admin.query('create database '+name)
      await admin.query('revoke all on database '+name+' from public')
    }
    await admin.query('ALTER DATABASE querymind_app OWNER TO qm_app')
  } finally {await admin.end()}
  const demo=await connect('querymind_demo')
  try{
    // Seed once: re-running demo.sql would restore rows that users deleted through approved writes.
    if(!(await demo.query("select to_regclass('commerce.orders') is not null as seeded")).rows[0].seeded)
      await demo.query(fs.readFileSync(path.join(root,'infrastructure/database/demo.sql'),'utf8'))
    await demo.query(fs.readFileSync(path.join(root,'infrastructure/database/writer.sql'),'utf8'))
  }finally{await demo.end()}
  const app=await connect('querymind_app')
  try{
    const transfers=await app.query("SELECT format('ALTER TABLE %I.%I OWNER TO qm_app',n.nspname,c.relname) AS command FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relkind='r' AND c.relowner='qm_admin'::regrole")
    for(const item of transfers.rows)await app.query(item.command)
  }finally{await app.end()}
  fs.writeFileSync(path.join(local,'db.env'),'APP_DATABASE_CONNECTION_STRING=Host=127.0.0.1;Port=55432;Database=querymind_app;Username=qm_app;Password='+secrets.app+';Maximum Pool Size=5\nDEMO_DATABASE_CONNECTION_STRING=Host=127.0.0.1;Port=55432;Database=querymind_demo;Username=qm_reader;Password='+secrets.reader+';Maximum Pool Size=5\nDEMO_WRITER_DATABASE_CONNECTION_STRING=Host=127.0.0.1;Port=55432;Database=querymind_demo;Username=qm_writer;Password='+secrets.writer+';Maximum Pool Size=5\n')
}
main().catch(error=>{console.error(error.message);process.exitCode=1})
