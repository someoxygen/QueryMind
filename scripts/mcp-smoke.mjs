import assert from 'node:assert/strict'
import {randomUUID} from 'node:crypto'
const origin=process.env.QM_TEST_URL?.replace(/\/api\/v1$/,'')??'http://127.0.0.1:5080'
const account={email:randomUUID()+'@example.invalid',password:randomUUID()+'!Aa2'}
async function rest(path,body,token,method='POST'){
 const response=await fetch(origin+'/api/v1'+path,{method,headers:{'Content-Type':'application/json',...(token?{Authorization:'Bearer '+token}:{})},body:body===undefined?undefined:JSON.stringify(body)})
 assert.ok(response.ok,path+' '+response.status)
 const text=await response.text();return text?JSON.parse(text):null
}
await rest('/auth/register',account)
const login=(await rest('/auth/login',account)).accessToken
const w=await rest('/workspaces/',{name:'HTTP MCP'},login)
const p='/workspaces/'+w.id+'/mcp/grants'
const grant=await rest(p,{allowQuery:false},login)
let id=1,version='2025-11-25'
async function rpc(method,params,token=grant.token,status=200){
 const r=await fetch(origin+'/mcp',{method:'POST',headers:{Authorization:'Bearer '+token,Accept:'application/json, text/event-stream','Content-Type':'application/json','MCP-Protocol-Version':version},body:JSON.stringify({jsonrpc:'2.0',id:id++,method,params})})
 assert.equal(r.status,status,method+' HTTP '+r.status)
 if(status!==200)return
 const raw=await r.text();return JSON.parse(raw.startsWith('{')?raw:raw.split('\n').find(s=>s.startsWith('data:')).slice(5))
}
const init=await rpc('initialize',{protocolVersion:version,capabilities:{},clientInfo:{name:'querymind-smoke',version:'1'}})
version=init.result.protocolVersion
assert.ok(init.result.capabilities.tools)
assert.ok((await rpc('tools/list',{})).result.tools.some(t=>t.name==='querymind_execute_readonly_query'))
assert.ok((await rpc('resources/list',{})).result.resources.length)
assert.ok((await rpc('prompts/list',{})).result.prompts.length)
const denied=await rpc('tools/call',{name:'querymind_execute_readonly_query',arguments:{sql:'SELECT id FROM orders LIMIT 1'}})
assert.ok(denied.result?.isError||denied.error)
const execute=await rest(p,{allowQuery:true},login)
const data=await rpc('tools/call',{name:'querymind_execute_readonly_query',arguments:{sql:'SELECT id FROM orders LIMIT 1'}},execute.token)
assert.ok(data.result.content.length && !data.result.isError)
await rest(p+'/'+execute.id,undefined,login,'DELETE')
await rpc('tools/list',{},execute.token,401)
console.log('HTTP MCP handshake, discovery, resources, prompts, scoped execution and revocation passed.')
