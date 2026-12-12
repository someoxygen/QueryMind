import {execFileSync} from 'node:child_process'
import {readFileSync} from 'node:fs'
const paths=execFileSync('git',['ls-files','-co','--exclude-standard','-z'],{encoding:'utf8'}).split('\0').filter(Boolean)
for(const path of paths){
 if(/(^|\/)(\.env|postgres\.json|db\.env)$/.test(path))throw Error('Local credential file: '+path)
 const text=readFileSync(path,'utf8')
 if(/-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----|\bAIza[\w-]{35}\b|\bgsk_[A-Za-z0-9]{48,}\b/.test(text))throw Error('Credential signature: '+path)
}
console.log('Checked '+paths.length+' project files.')
