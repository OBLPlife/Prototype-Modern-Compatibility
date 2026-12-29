"""Explicit original copies and both installers are inputs. Never start the game."""
from pathlib import Path
import hashlib, json, shutil, subprocess, os, sys, struct, zipfile, time, datetime
W=Path(__file__).resolve().parent
old,variants,stock,tag=Path(sys.argv[1]),Path(sys.argv[2]),Path(sys.argv[3]),sys.argv[4]
assert tag.isalnum() and stock.is_dir() and variants.is_dir()
cases=W/'cases'/tag
proof=W/'evidence'/tag
cases.mkdir(parents=True);proof.mkdir(parents=True)
assert cases.resolve().is_relative_to(W.resolve()) and not cases.is_symlink()
engine='prototypeenginef.dll';ex='prototypef.exe';dll='PrototypeModern.dll'
launcher='PrototypeModern_Start.exe'
capture='PrototypeModern.Capture'
record='PrototypeModern.ResourceBackup/manifest.json'
log='PrototypeModern.Install.log'
def h(b):return hashlib.sha256(b).hexdigest()
def sha(p):return h(p.read_bytes())
def tree(d):
 return {p.relative_to(d).as_posix():sha(p) for p in sorted(d.rglob('*')) if p.is_file()}
def save(f,b):
 (proof/f).write_text(json.dumps(b,ensure_ascii=False,indent=2)+'\n',encoding='utf8')
def check(p):return p.is_relative_to(cases) and p.resolve().is_relative_to(cases.resolve())
orig={n:sha(stock/(n+'.original')) for n in [engine,ex]}
assert orig[engine]=='d331be205bdde99897952ee88261ab7e63c5c65e36a4660e2a367886a3537071'
def name(lang):return 'Prototype_Modern_Compatibility_'+lang+'_Setup.exe'
def make(d,lang,base=variants,valid=True,missing=False):
 assert check(d)
 d.mkdir()
 (d/name(lang)).write_bytes((base/name(lang)).read_bytes())
 if valid:
  for f in [ex]+([] if missing else [engine]):shutil.copyfile(stock/(f+'.original'),d/f)
  for path in ['player.sav','settings.ini','other-patch.txt']:(d/path).write_bytes(b'isolation sentinel '+path.encode())
 return tree(d)
def stable(d,before):
 now=tree(d)
 for n in [ex,'player.sav','settings.ini','other-patch.txt']:
  assert now[n]==before[n],n
 assert not any(n.endswith('.tmp') for n in now)
 return now
def restored(d,before):
 now=stable(d,before)
 assert all(now[n]==v for n,v in before.items()),[n for n,v in before.items() if now.get(n)!=v]
 extra=[n for n in now if n not in before and n!=log and not n.startswith(('PrototypeModern.ResourceBackup/','PrototypeModern.Backup/'))]
 assert not extra,extra
 return now
def gamefiles(t):return {k:v for k,v in t.items() if k!=log}
def installed(d,before,previous=False):
 now=stable(d,before)
 assert now[engine]!=before[engine] and now[dll] in (sha(W/'payload/module'),h((W/'payload/module').read_bytes().replace(b'Prototype Modern Compatibility Patch 0.3.4',b'Prototype Modern Compatibility Patch 0.3.3'))) and now[launcher]==sha(W/'payload'/('startupBridge' if previous or lang=='CN' else 'startupBridgeEN'))
 assert now['PrototypeModern.ResourceBackup/'+before[engine]+'.original']==before[engine]
 r=json.loads((d/record).read_text(encoding='utf-8-sig'))
 assert r['state']=='installed' and all(now[i['name']]==i['installed'] for i in r['files'])
 assert (d/'PrototypeModern_Play.lnk').read_bytes()[:4]==b'L\0\0\0'
 for k,n in [('captureBootstrap','auto_capture.ps1'),('captureText','capture_text.py'),('captureEngine','capture_engine.py')]:
  assert now[capture+'/'+n]==sha(W/'payload'/k)
 with zipfile.ZipFile(W/'payload/captureRuntime') as z:
  for n in z.namelist():assert now[capture+'/'+n]==h(z.read(n)),n
 assert str(d/capture/'auto_capture.ps1') in (d/'PrototypeModern.Performance.ini').read_text(encoding='utf-16')
 return now
def invoke(path,args,cwd):
 p=subprocess.run([str(path),*list(map(str,args))],cwd=cwd,capture_output=True,timeout=75,creationflags=subprocess.CREATE_NO_WINDOW)
 msg=(p.stdout+p.stderr).decode('utf8','replace')
 return p.returncode,msg
def prior(d,lang,op):
 code,msg=invoke(W/'Prior.exe',[d/name(lang),op],decoy)
 assert code==0,msg
 return msg
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def operation(d,lang,mode,key):
 output=proof/(lang+'-'+key+'.json');assert check(d) and not output.exists()
 code,msg=invoke(W/'ControlsProbe.exe',[d/name(lang),mode,lang,output],decoy)
 print(lang,key,code,msg.strip()[:150],flush=True)
 assert code==0,(key,msg[:230],read(output)['info'] if output.exists() else '')
 meta=read(output)
 t=meta['trace'];v=[x['pct'] for x in t if x['pct']>=0]
 assert not meta['errors'] and t[0]['pct']==0 and v==sorted(v) and all(x['label']==str(x['bar'])+'%' for x in t)
 assert v.count(100)==int(mode in ('install','restore'))
 assert not v.count(100) or t[-1]['pct']==100
 assert tree(decoy)==frozen,'working directory altered'
 results.append({k:meta[k] for k in ('lang','mode','max','events','pumps','rollback','disposed','warnings','notices','errors')}|{'key':key,'trace':output.name,'sha256':sha(output)})
 save('steps.json',results)
 return meta
def stage(d):
 return json.loads((d/log).read_text(encoding='utf-8-sig').splitlines()[-1])['phase']
def alter_entry(d):
 raw=bytearray((d/engine).read_bytes())
 pe=struct.unpack_from('<I',raw,60)[0];count=struct.unpack_from('<H',raw,pe+6)[0];sec=pe+24+struct.unpack_from('<H',raw,pe+20)[0]
 for k in range(count):
  size,rva,length,ptr=struct.unpack_from('<4I',raw,sec+40*k+8)
  if rva<=0x85efb0<rva+length:
   raw[ptr+0x85efb0-rva]^=0x40;(d/engine).write_bytes(raw);return
 raise AssertionError('entry')
decoy=cases/'cwd'
frozen=make(decoy,'CN')
results=[]
details={'time':datetime.datetime.now().astimezone().isoformat(),'stock':orig,'assemblies':{},'method':'isolated .NET x86 host loads final installers, invokes their own hidden WinForms controls. No screenshots, physical UI, external game process or production writes.'}
for lang in ('CN','EN'):
 details['assemblies'][lang]={'previous':sha(old/name(lang)),'current':sha(variants/name(lang))}
 for gen,folder in [('old',old),('new',variants)]:
  d=cases/(lang+gen+'a06');make(d,lang,folder);alter_entry(d);before=tree(d)
  if gen=='old':
   r=prior(d,lang,'Install')
   assert 'maximum=100' in r and stage(d)=='completed',r
   details['assemblies'][lang]['old_partial']={'max':100,'phase':stage(d),'engine_unchanged':sha(d/engine)==before[engine]}
   save(lang+'-rev1-partial.json',{'progress':r,'phase':stage(d),'input':before[engine],'output':sha(d/engine),'module':sha(d/dll)})
   prior(d,lang,'Restore')
  else:
   operation(d,lang,'cancel','warning-cancel');assert tree(d)==before
   operation(d,lang,'partial','partial');assert stage(d)=='partial' and sha(d/engine)==before[engine] and sha(d/dll)==sha(W/'payload/module')
   operation(d,lang,'restore','partial-undo')
  restored(d,before)
  save('scope.json',details)
 if os.environ.get('LIMITED_A06'):continue
 d=cases/(lang+'empty');before=make(d,lang,valid=False)
 for act in ['install-wrong','restore-wrong']:
  info=operation(d,lang,act,act)['info']
  assert 'prototypeenginef.dll' in info and tree(d)==before
 for args in [['--install',str(decoy)],['--restore',str(decoy)],['--inspect',str(decoy/engine),str(d/'outside.json')]]:
  code,msg=invoke(d/name(lang),args,decoy)
  assert code!=0 and tree(d)==before and tree(decoy)==frozen,(args[0],code)
 details['assemblies'][lang]['unsupported_arguments_rejected']=3
 d=cases/(lang+'normal')
 before=make(d,lang,old)
 prior(d,lang,'Install')
 a=installed(d,before,True);save(lang+'-previous-installed.json',a)
 prior(d,lang,'Restore');restored(d,before)
 d.rename(cases/(lang+'previous'))
 before=make(d,lang);save(lang+'-before.json',before)
 operation(d,lang,'install','install')
 b=installed(d,before);save(lang+'-current-installed.json',b)
 assert b[dll]==sha(W/'payload/module') and a[dll]!=b[dll]
 exceptions={log,launcher,dll,name(lang),record,'PrototypeModern_Play.lnk'}
 diffs=sorted(k for k in set(a)|set(b) if a.get(k)!=b.get(k))
 assert not set(diffs)-exceptions,diffs
 details['assemblies'][lang]['diff']=diffs
 details['assemblies'][lang]['unchanged_count']=len(a)-len(diffs)
 operation(d,lang,'install-repeat','repeat')
 assert gamefiles(b)==gamefiles(tree(d)) and stage(d)=='unchanged'
 original=(d/dll).read_bytes()
 (d/dll).write_bytes(original+b'foreign')
 beforeconf=tree(d)
 operation(d,lang,'restore-conflict','ownership')
 assert gamefiles(tree(d))==gamefiles(beforeconf)
 (d/dll).write_bytes(original)
 x=operation(d,lang,'restore-fail','restore-locked')
 afterfail=tree(d);save(lang+'-restore-failure-state.json',afterfail)
 assert x['rollback'] and gamefiles(afterfail)==gamefiles(b) and stage(d)=='failed'
 operation(d,lang,'restore','restore')
 after=restored(d,before);save(lang+'-after.json',after)
 operation(d,lang,'restore-noop','restore-again')
 assert gamefiles(tree(d))==gamefiles(after) and stage(d)=='unchanged'
 for failure in ('install-fail','verify-fail','rollback-conflict'):
  d=cases/(lang+failure);before=make(d,lang)
  v=operation(d,lang,failure,failure)
  assert v['rollback'] and stage(d)=='failed'
  if failure!='verify-fail':
   assert (d/dll).is_dir()
   (d/dll).rmdir()
  if failure!='rollback-conflict':
   assert sha(d/engine)==before[engine] and read(d/record)['state']=='restored'
  else:
   assert read(d/record)['state']=='prepared' and sha(d/engine)!=before[engine] and engine in v['info'],v['info']
   operation(d,lang,'restore','recover-prepared')
  restored(d,before)
 save('scope.json',details)
assert orig=={n:sha(stock/(n+'.original')) for n in [engine,ex]}
save('complete.json',{'passed':len(results),'input_unchanged':True,'working_directory_unchanged':tree(decoy)==frozen,'scope':details})
print('completed',len(results))
