// Verify recorded execution results against the deterministic target; no provider calls.
const fs=require('node:fs')
const {createHash}=require('node:crypto')
const {Client}=require('../.local/node_modules/pg')
const file='tests/evaluation/questions.json'
async function main(){
 const db=new Client({host:'127.0.0.1',port:Number(process.env.QM_TEST_PGPORT??55432),user:'qm_reader',password:process.env.QM_TEST_READER_PASSWORD??require('../.local/postgres.json').reader,database:'querymind_demo'})
 await db.connect()
 try{
 const cases=JSON.parse(fs.readFileSync(file))
 for(const c of cases){
   if(!c.referenceSql)continue
   const result=await db.query({text:c.referenceSql,rowMode:'array'})
   const stable=result.rows.map(r=>r.map(x=>x instanceof Date?x.toLocaleDateString('sv-SE'):x))
   const value={rows:stable.length,firstRow:stable[0]??null,sha256:createHash('sha256').update(JSON.stringify(stable)).digest('hex')}
   if(process.argv.includes('--record'))c.expectedResult=value
   else require('node:assert/strict').deepEqual(value,c.expectedResult,c.question)
 }
 if(process.argv.includes('--record'))fs.writeFileSync(file,JSON.stringify(cases,null,2)+'\n')
 console.log('Checked '+cases.filter(c=>c.referenceSql).length+' PostgreSQL result fixtures; '+cases.filter(c=>!c.referenceSql).length+' clarification/refusal cases in corpus.')
 }finally{await db.end()}
}
main().catch(e=>{console.error(e.message);process.exitCode=1})
