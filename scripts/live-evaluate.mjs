import fs from 'node:fs'
import {randomUUID} from 'node:crypto'
import assert from 'node:assert/strict'
if(!process.argv.includes('--live-free-provider'))throw Error('Live evaluation requires --live-free-provider and an administrator-approved free account.')
const origin='http://127.0.0.1:5080/api/v1'
const maxCases=Number(process.env.QM_EVAL_CASES??1)
if(!Number.isInteger(maxCases)||maxCases<1||maxCases>40)throw Error('QM_EVAL_CASES must be 1–40')
let access=''
async function request(path,body){
 const r=await fetch(origin+path,{method:body===undefined?'GET':'POST',headers:{'Content-Type':'application/json',...(access?{Authorization:'Bearer '+access}:{})},body:JSON.stringify(body)})
 if(!r.ok)throw Error('Evaluation stopped: '+r.status+' at '+path)
 return JSON.parse(await r.text()||'null')
}
if(!(await request('/status')).providers.length)throw Error('No approved free chat provider.')
const account={email:randomUUID()+'@example.invalid',password:randomUUID()+'!Az9'}
await request('/auth/register',account)
access=(await request('/auth/login',account)).accessToken
const workspace=(await request('/workspaces/',{name:'Live model evaluation'})).id
const path='/workspaces/'+workspace
const cases=JSON.parse(fs.readFileSync('tests/evaluation/questions.json')).slice(0,maxCases)
const metrics=[]
for(const item of cases){
 const start=performance.now()
 const response=await request(path+'/ask',{text:item.question})
 let equivalent=null
 if(item.referenceSql && response.sql){
  const reference=await request(path+'/query',{sql:item.referenceSql}),actual=await request(path+'/query',{sql:response.sql})
  try{assert.deepEqual(actual.rows,reference.rows);equivalent=true}catch{equivalent=false}
 }
 metrics.push({question:item.question,provider:response.provider,resultEquivalent:equivalent,proposedSql:!!response.sql,tools:response.steps,citations:response.citations,durationMs:Math.round(performance.now()-start)})
}
console.log(JSON.stringify({metrics,usage:await request(path+'/usage')},null,2))
