const {Client}=require('../.local/node_modules/pg')
const {reader}=require('../.local/postgres.json')
const assert=require('node:assert/strict')
async function main(){
 const cfg={host:'127.0.0.1',port:55432,user:'qm_reader',password:reader}
 const db=new Client({...cfg,database:'querymind_demo'})
 await db.connect()
 try{
   await db.query('BEGIN READ WRITE')
   await assert.rejects(db.query('UPDATE commerce.orders SET status=status WHERE false'),e=>e.code==='42501')
   await db.query('ROLLBACK')
   const counts=await db.query('SELECT (SELECT count(*) FROM commerce.orders)::int AS orders,(SELECT count(*) FROM commerce.order_items)::int AS lines')
   assert.deepEqual(counts.rows[0],{orders:5000,lines:15000})
 }finally{await db.end()}
 const app=new Client({...cfg,database:'querymind_app'})
 await assert.rejects(app.connect(),e=>e.code==='42501')
 console.log('Verified explicit read-write transaction cannot modify commerce, application database access denied, deterministic row counts match.')
}
main().catch(e=>{console.error(e.message);process.exitCode=1})
