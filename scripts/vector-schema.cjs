const {Client}=require('../.local/node_modules/pg')
const {admin}=require('../.local/postgres.json')
const fs=require('node:fs')
async function main(){
 const db=new Client({host:'127.0.0.1',port:55432,user:'qm_admin',password:admin,database:'querymind_app'})
 await db.connect()
 try{await db.query(fs.readFileSync('infrastructure/database/vector.sql','utf8'))
 await db.query('ALTER TABLE knowledge_embeddings OWNER TO qm_app')
 const version=await db.query("SELECT extversion FROM pg_extension WHERE extname='vector'")
 console.log('Installed pgvector '+version.rows[0].extversion)
 }finally{await db.end()}
}
main().catch(e=>{console.error(e.message);process.exitCode=1})
