import assert from 'node:assert/strict'
import {randomUUID} from 'node:crypto'
const root=process.env.QM_TEST_URL??'http://127.0.0.1:5080/api/v1'
async function req(path,body,token,status=200){
 const r=await fetch(root+path,{method:body===undefined?'GET':'POST',headers:{'Content-Type':'application/json',...(token?{Authorization:'Bearer '+token}:{})},body:JSON.stringify(body)})
 assert.equal(r.status,status,path+' status '+r.status)
 const text=await r.text();return text?JSON.parse(text):null
}
async function user(){
 const account={email:randomUUID()+'@example.invalid',password:randomUUID()+'!Aa9'}
 await req('/auth/register',account)
 return (await req('/auth/login',account)).accessToken
}
const a=await user(),b=await user()
const w=await req('/workspaces/',{name:'Integration smoke'},a)
const p='/workspaces/'+w.id
await req(p+'/schema',undefined,b,404)
assert.ok((await req(p+'/schema',undefined,a)).some(c=>c.table==='returns'))
const count=(await req('/overview')).totals.rows[0][1]
assert.equal(count,4783)
assert.equal((await req(p+'/query',{sql:'select id from orders order by id desc limit 1'},a)).rows[0][0],5000)
// SQL that changes data never runs directly: it returns 409 with an approval the user must confirm in the browser.
const pending=await req(p+'/query',{sql:'DELETE FROM orders'},a,409)
assert.equal(pending.code,'write_approval_required')
assert.equal((await req(p+'/query',{sql:'select count(*) from orders'},a)).rows[0][0],5000)
await req(p+'/approvals/'+pending.approvalId+'/cancel',{},a,204)
await req(p+'/approvals/'+pending.approvalId+'/confirm',{},a,404)
await req(p+'/query',{sql:'select missing_column from orders'},a,400)
assert.equal((await req(p+'/assets/history',undefined,a)).length,2)
await req(p+'/assets/report',{title:'Recent orders',body:'select * from orders limit 2'},a)
await req(p+'/assets/report',undefined,b,404)
for(const text of ['Net revenue','Net gelir']) assert.ok((await req(p+'/retrieval',{text},a)).some(c=>c.title.startsWith('Net Revenue')))
const tools=await req(p+'/mcp/tools',undefined,a)
assert.equal(tools.length,6)
const call=await req(p+'/mcp/tools/calculate_percentage_change',{previous:100,current:115},a)
assert.ok(JSON.stringify(call.content).includes('15'))
await req(p+'/mcp/tools/unknown',{},a,404)
if(!(await req('/status')).providers.length)await req(p+'/ask',{text:'monthly revenue'},a,503)
await req('/admin/summary',undefined,a,403)
assert.equal((await req(p+'/query',{sql:'SELECT id FROM orders LIMIT 9999'},a)).rows.length,1000)
assert.ok((await req(p+'/explain',{sql:'SELECT id FROM orders LIMIT 2'},a)).rows.length)
assert.ok((await req(p+'/relationships',undefined,a)).rows.length>=10)
assert.equal((await req(p+'/schema/refresh',{},a)).tables,12)
const lookup=await req(p+'/retrieval',{text:'supplier_id'},a)
assert.ok(lookup.some(x=>x.title==='commerce.products'))
await req(p+'/assets/knowledge',{title:'Version test',body:'uniqueoldmarker'},a)
await req(p+'/assets/knowledge',{title:'Version test',body:'uniquenewmarker'},a)
assert.equal((await req(p+'/retrieval',{text:'uniqueoldmarker'},a)).length,0)
assert.equal((await req(p+'/retrieval',{text:'uniquenewmarker'},a)).length,1)
console.log('Passed authentication, isolation, commerce, history, reports, bilingual retrieval, MCP discovery/invocation and free-AI status checks.')
