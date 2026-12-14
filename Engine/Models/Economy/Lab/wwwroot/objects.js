'use strict';
const $=id=>document.getElementById(id);
const put=(id,html)=>$(id).innerHTML=html;
const txt=(id,text)=>$(id).textContent=text;
const esc=s=>String(s??'').replace(/[&<>'"]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;',"'":'&#39;','"':'&quot;'}[c]));
const num=x=>x==null?'—':(+x||0).toLocaleString('uk-UA',{maximumFractionDigits:3});
const sign=x=>x>0?'+'+num(x):num(x);
const color=x=>x>0?'plus':x<0?'minus':'';
const opt=(id,name,active)=>'<option value="'+esc(id)+'"'+(active?' selected':'')+'>'+esc(name)+'</option>';
const press=(el,b)=>el.setAttribute('aria-pressed',String(b));
const selected=(selector,key,v)=>document.querySelectorAll(selector).forEach(el=>press(el,el.dataset[key]===v));
const check=(ok,s)=>{if(!ok)throw Error(s)};
const clone=structuredClone;
const moment=hour=>Math.floor(hour/24)+' діб '+(hour%24?hour%24+' год':'');
let q,base,run,ref,pos=0,view='flow',metric='food',timer,debounce,requestId=0,controller;
let handlers={},applyDialog,axis,needsBuild=true;
const templates=()=>q.setup.catalog.templates;
const current=()=>q.model?(isEstate()?templates().manor:templates().village):q.setup.scenario.sites.find(n=>n.id===q.site);
const kind=n=>q.setup.catalog.types.find(t=>t.id===n.type);
const family=()=>current()?.fields.find(f=>f.id===q.field);
const rules=()=>q.setup.catalog.rules;
const isFamily=()=>q.level==='household';
const isEstate=()=>q.level==='manor';
const eligible=level=>q.setup.scenario.sites.filter(n=>level==='manor'?kind(n)?.collectsRent:
 kind(n)?.households&&(level==='village'||n.fields.length));
const point=()=>run.points[pos];
const fName=id=>q.model?(id===q.site?'Поточний тип':isEstate()?'Село':'Маєток'):q.setup.scenario.sites.find(n=>n.id===id)?.name??id;
const good=id=>q.setup.catalog.goods.find(g=>g.id===id)?.name??id;
function message(s=''){$('error').hidden=!s;txt('error',s)}
function fail(e){stop();message(e.message||String(e))}
function guarded(fn){return async(...args)=>{try{await fn(...args)}catch(e){fail(e)}}}
async function api(body,signal,url='/api/study'){
 const res=await fetch(url,body?{method:'POST',body:JSON.stringify(body),headers:{'Content-Type':'application/json'},signal}:{});
 const raw=await res.text();
 let data;
 try{data=JSON.parse(raw)}catch{throw Error('Перевірте формат чисел і цілі значення часу, населення та поголів’я.')}
 if(!res.ok) throw Error(data.error||'Неправильні дані досліду.');
 return data;
}
function stop(){
 clearInterval(timer);timer=null;txt('play','▶ Пуск');
}
function unpin(){
 ref=null;txt('pin','＋ Зафіксувати A');
 document.querySelector('[data-view="compare"]').hidden=true;
 if(view==='compare')view='flow';
}
function configure(scope,siteId,fieldId){
 const n=eligible(scope).find(n=>n.id===siteId)??eligible(scope)[0];
 check(n,'Для цього рівня у світі бракує об’єктів.');
 const h=scope==='household'?(n.fields.find(f=>f.id===fieldId)??n.fields[0]).id:null;
 if(h!==q.field||n.id!==q.site){
  if(q.field!=null)q.boundaries[JSON.stringify([q.site,q.field])]={food:q.food,tools:q.tools};
  const saved=q.boundaries[JSON.stringify([n.id,h])];
  q.food=saved?.food??null;q.tools=saved?.tools??null;
 }
 q.site=n.id;q.field=h;q.level=scope;
}
function profile(){
 return {format:'economy.model',version:1,name:q.name,catalog:q.setup.catalog,
  trial:{...q.trial,level:q.level,linked:q.linked,days:q.days,rentSources:q.rentSources}};
}
function openModel(m){
 check(m.format==='economy.model'&&m.version===1&&m.catalog?.templates&&m.trial,'Невідомий формат моделі.');
 const t=m.trial;
 q={model:true,setup:{catalog:m.catalog},name:m.name,trial:t,level:t.level,days:t.days,linked:t.linked,rentSources:t.rentSources};
 base=clone(q);unpin();metric='food';view='flow';refresh(true,true);
}
function install(input){
 const old=q;
 try{
  const setup=input.setup??input;
  check(setup?.catalog?.rules&&setup.scenario?.sites?.length,'Оберіть файл досліду або початковий світ із поселеннями.');
  q={setup,boundaries:input.boundaries??{},site:input.site,field:input.field,linked:!!input.linked,days:input.days??28,
     food:input.food??null,tools:input.tools??null,rentSources:!!input.rentSources};
  const preferred=input.level??(current()&&kind(current())?.collectsRent?'manor':'household');
  const level=[preferred,'household','village','manor'].find(k=>eligible(k).length);
  check(level,'У цьому світі немає сіл і маєтків.');
  configure(level,input.site,input.field);
  check([7,14,28,90,180,365,730].includes(q.days),'Невідомий період.');
  base=clone(q);
 }catch(e){q=old;throw e}
 unpin();metric='food';view='flow';refresh(true,true);
}
function selectObject(level,id,field){
 if(q.model)q.level=level;else configure(level,id,field);
 unpin();view='flow';metric='food';refresh(true,true);
}
function refresh(build=false,toEnd=false,delay=0){
 stop();clearTimeout(debounce);controller?.abort();const id=++requestId;
 needsBuild=needsBuild||build;
 $('report').setAttribute('aria-busy','true');
 for(const name of ['pin','csv','save','world','play','seek','step','cycle','day','begin'])$(name).disabled=true;
 txt('status','Обчислення…');
 debounce=setTimeout(async()=>{
  controller=new AbortController();
  try{
   const result=q.model?await api(profile(),controller.signal,'/api/model/study'):await api(q,controller.signal);
   if(id!==requestId)return;
   const hour=toEnd||!run?Infinity:point().sample.hour;
   run=result;if(q.model)q.site=result.observedSite;message();
   pos=Math.min(run.points.length-1,Math.floor(hour/rules().stepHours));
   if(!q.model&&isFamily()&&!q.linked){q.food??=run.initialFood;q.tools??=run.initialTools}
   if(needsBuild){buildForm();needsBuild=false}
   txt('status','');$('report').setAttribute('aria-busy','false');
   for(const name of ['pin','csv','save','world','play','seek','step','cycle','day','begin'])$(name).disabled=false;
   render();
  }catch(e){
   if(id!==requestId||e.name==='AbortError')return;
   txt('status','Не застосовано');
   if(needsBuild&&q){try{buildForm()}catch{}}
   fail(e);
  }
 },delay);
}
function control(key,label,value,set,min=0,max=null,step=1,unit=''){
 handlers[key]=set;
 const range=max===null?'':'<input type="range" id="slide-'+key+'" data-slide="'+key+'" aria-label="'+esc(label)+'" min="'+min+'" max="'+Math.max(max,value)+'" step="'+step+'" value="'+value+'">';
 return '<div class="param '+(range?'':'wide')+'"><label for="p-'+key+'">'+esc(label+unit)+'</label>'+range+
 '<input type="number" id="p-'+key+'" data-param="'+key+'" min="'+min+'" step="'+step+'" value="'+esc(value)+'"></div>';
}
function toggle(key,label,v,set){
 handlers[key]=set;
 return '<label class="check"><input type="checkbox" data-toggle="'+key+'" id="p-'+key+'" '+(v?'checked':'')+'>'+esc(label)+'</label>';
}
function group(h,rows,tip=''){
 return '<section class="group"><h3>'+esc(h)+'</h3>'+rows+(tip?'<p>'+esc(tip)+'</p>':'')+'</section>';
}
function chooseLists(){
 const n=current();
 txt('worldName',q.model?'Модель':q.setup.scenario.name);
 $('modelName').hidden=!q.model;$('standard').hidden=!!q.model;
 if(q.model)$('modelName').value=q.name;
 $('site').hidden=!!q.model;$('field').hidden=!!q.model||!isFamily();
 txt('title',q.model?'Шаблон типу':'Параметри');
 txt('save',q.model?'Зберегти модель':'Зберегти дослід');
 selected('[data-level]','level',q.level);
 for(const el of document.querySelectorAll('[data-level]'))el.disabled=!q.model&&!eligible(el.dataset.level).length;
 press($('linked'),q.linked);press($('alone'),!q.linked);
 if(!q.model){
  put('site',eligible(q.level).map(s=>opt(s.id,s.name,s.id===q.site)).join(''));
  put('field',n.fields.map(f=>opt(f.id,'Двір '+f.id,f.id===q.field)).join(''));
 }
 $('duration').value=q.days;
 const metrics={food:'Запас їжі',balance:'Сальдо їжі',shortage:'Невидані пайки',tools:'Реманент',fund:'Посівний фонд',sown:'Засіяно',cattle:'Поголів’я',coins:'Срібло'};
 if(isEstate()){delete metrics.fund;delete metrics.sown;delete metrics.cattle}
 if(isFamily())delete metrics.coins;
 if(!metrics[metric])metric='food';
 put('metric',Object.entries(metrics).map(([k,v])=>opt(k,v,metric===k)).join(''));
}
function buildForm(){
 handlers={};chooseLists();
 const n=current(),r=rules(),f=r.farm,h=isFamily()?(q.model?templates().household:family()):null,t=kind(n),sites=q.setup.scenario?.sites;
 const single=isFamily()&&!q.linked;
 let form='';
 function row(key,label,o,k,min=0,max=null,step=1,factor=1){
  const v=+(Number((o[k]??0)*factor).toFixed(8));
  return control(key,label,v,x=>o[k]=x/factor,min,max,step);
 }
 if(h){
  form+=group('Родина й поле',
    row('people','Людей',h,'people',f.minPeople,f.maxPeople)+row('sown','Посів',h,'sown',0,f.seedMax)+
    row('water','Вода, %',h,'water',0,150,1,100)+row('efficiency','Ефективність, %',h,'efficiency',0,150,1,100)+
    row('cattle','Худоба, голів',h,'cattle',0,6),
    'Без посіву вкажіть 0. Межі посіву від '+num(f.seedMin)+' до '+num(f.seedMax)+'. Для повної обробки потрібно '+f.fullCrew+' ос.');
 }else if(q.model){
  form+=isEstate()?group('Маєток',row('people','Мешканців',n,'population',0,80)):
   group('Склад села',row('count','Господарств',n,'count',1,60),
    'Родини створюються за спільним шаблоном господарства.');
 }else if(!isEstate()){
  form+=group('Господарства',
   control('count','Кількість',n.fields.length,v=>{
    check(Number.isInteger(v)&&v>=1&&v<=20000,'Кількість має бути від 1 до 20 000.');
    const known=new Set(sites.flatMap(s=>s.fields.map(h=>h.id)));
    n.fields.length=Math.min(n.fields.length,v);
    for(let i=1;n.fields.length<v;i++){
     const id=n.id+'-'+i;if(known.has(id))continue;
     n.fields.push({id,people:f.fullCrew,sown:f.seedMax,cattle:0,water:1,efficiency:1});
    }
   },1,Math.max(n.fields.length,50))+
   '<button class="text" id="families">Змінити родини й поля…</button>',
   'Нові родини отримують повний склад і посів. Спільний запас не змінюється.');
 }else{
  let sources=sites.filter(s=>s.fields.length&&s.influence?.[n.id]>0);
  form+=group('Двір і володіння',row('people','Мешканців',n,'population',0,80)+
    (!q.linked?toggle('rentSources','Врахувати села, що платять ренту',q.rentSources,v=>q.rentSources=v):'')+
    ((q.linked||q.rentSources)?sources.map((s,i)=>row('share'+i,s.name+' · вплив, %',s.influence,n.id,0,100,1,100)).join(''):''),
    'Сіл із рентою у світі — '+sources.length+'.');
 }
 const store=q.model?q.trial:q;
 form+=group(single?'Тестовий контур села':(isEstate()?'Запаси маєтку':'Спільні запаси села'),
   (single?row('food','Їжа, пайків',store,'food',0,84,.5)+row('tools','Реманент',store,'tools',0,6,.1):
     row('food','Їжа, пайків',n.stock,r.food,0,null,'any')+row('tools','Реманент',n.stock,r.tools,0,null,'any')+
     row('coins','Срібло',n,'coins',0,null,'any'))+
   (q.model&&!isEstate()?row('influence','Тестовий вплив, %',q.trial,'influence',0,100,1,100):'')+
   (n.influence?Object.entries(n.influence).map(([owner],i)=>row('influence'+i,'Вплив, % · '+fName(owner),n.influence,owner,0,100,1,100)).join(''):'')+
   (!isEstate()?row('rent','Межа ренти, %',f,'rentCap',0,100,1,100):''),
   single?'Їжа й реманент на старті. Село видає раціони та насіння з цього запасу.':'');
 if(!isFamily()){
  const available=q.setup.catalog.recipes.filter(rec=>t.recipes.includes(rec.id));
  if(available.length)form+=group('Майстерня',
   '<label class="param wide">Рецепт<select id="craft">'+opt('','Вимкнено',!n.recipe)+available.map(rc=>opt(rc.id,rc.name,n.recipe===rc.id)).join('')+'</select></label>'+
   (n.recipe?row('workers','Працівники',n,'workers',0,40):''));
 }
 if(q.model&&isEstate()){
  form+=group('Джерело ренти',(!q.linked?toggle('rentSources','Рента за моделлю села',q.rentSources,v=>q.rentSources=v):'')+
    (q.linked||q.rentSources?row('influence','Тестовий вплив, %',q.trial,'influence',0,100,1,100):''));
 }
 if(q.linked||q.model&&!isFamily()){
  const context=q.model?q.trial:q.setup.scenario;
  form+=group('Ринок і шляхи',(q.linked?toggle('trade','Торгівля у досліді',context.autoTrade,v=>context.autoTrade=v):'')+
    (q.linked&&q.model?row('distance','Тестовий шлях, км',q.trial,'distance',1,100):'')+
    row('wagons','Каравани',n,'wagons',0,10)+row('reserve','Резерв, діб',n,'reserveDays',0,30,.5)+
    '<button class="text" id="prices">Ціни й потреби…</button>');
 }
 put('settings',form);
 if($('families'))$('families').onclick=editFamilies;
 if($('prices'))$('prices').onclick=editPrices;
 if($('craft'))$('craft').onchange=e=>{n.recipe=e.target.value||null;n.workers=n.recipe?(n.workers||1):0;refresh(true)};
}
$('settings').addEventListener('input',guarded(e=>{
 const el=e.target,k=el.dataset.slide||el.dataset.param||el.dataset.toggle;
 if(!k)return;
 if(el.type==='checkbox'){handlers[k](el.checked);refresh(true);return}
 const input=$('p-'+k);
 if(el.dataset.slide)input.value=el.value;
 if(input.value===''||!Number.isFinite(input.valueAsNumber))return;
 const v=input.valueAsNumber;
 const slider=$('slide-'+k);
 if(slider)slider.value=v;
 if(k==='count'&&el.type==='number'&&!q.model)return;
 handlers[k](v);refresh(false,false,230);
}));
$('settings').addEventListener('change',guarded(e=>{
 if(e.target.type!=='number')return;
 if(e.target.value===''){buildForm();return}
 if(e.target.dataset.param==='count'&&!q.model){handlers.count(e.target.valueAsNumber);refresh(true)}
}));


function openDialog(title,content,apply){
 stop();applyDialog=apply;txt('dialogTitle',title);put('dialogBody',content);
 txt('dialogError','');$('apply').hidden=!apply;$('modal').showModal();
}
$('close').onclick=()=>$('modal').close();
$('apply').onclick=()=>{
 try{applyDialog();$('modal').close();refresh(true)}
 catch(e){txt('dialogError',e.message)}
};
const box=(key,label,v,type='number')=>'<label>'+esc(label)+'<input id="d-'+key+'" type="'+type+'" value="'+esc(v)+'"'+(type==='number'?' min="0" step="any"':'')+'></label>';
const val=key=>$('d-'+key).value;
function read(key){
 const v=val(key);check(v!==''&&Number.isFinite(+v)&&+v>=0,'Перевірте невід’ємні числові значення.');return +v;
}
function editFamilies(){
 const fields=current().fields,f=rules().farm;
 if(!fields.length)return message('Спочатку додайте господарства.');
 const draft=clone(fields);
 let selectedField=0;
 openDialog('Склад села','<select id="which">'+fields.map((h,i)=>opt(i,'Двір '+h.id)).join('')+'</select>'+
   '<div id="familyData" class="dialoggrid"></div><p><label><input id="allFields" type="checkbox"> Застосувати поточні значення до всіх родин</label></p>',
   ()=>{
    retain();
    current().fields=$('allFields').checked?draft.map(h=>({...draft[selectedField],id:h.id})):draft;
   });
 function set(){
  const h=draft[selectedField];
  put('familyData',box('people','Людей',h.people)+box('sown','Початковий посів',h.sown)+
   box('water','Вода, %',h.water*100)+box('eff','Ефективність, %',h.efficiency*100)+box('cattle','Худоба',h.cattle));
 }
 function retain(){
  const h={people:read('people'),sown:read('sown'),water:read('water')/100,efficiency:read('eff')/100,cattle:read('cattle')};
  check(Number.isInteger(h.people)&&h.people>=f.minPeople&&h.people<=f.maxPeople&&Number.isInteger(h.cattle)&&
    (!h.sown||h.sown>=f.seedMin&&h.sown<=f.seedMax),'Перевірте кількість людей, худоби й посів.');
  Object.assign(draft[selectedField],h);
 }
 $('which').onchange=()=>{
  try{retain();selectedField=+$('which').value;set();txt('dialogError','')}
  catch(e){$('which').value=selectedField;txt('dialogError',e.message)}
 };
 set();
}
function editPrices(){
 const goods=q.setup.catalog.goods,n=current();
 openDialog('Ринок · '+(n.name??kind(n).name),goods.map((g,i)=>'<h3>'+esc(g.name)+'</h3><div class="dialoggrid">'+
  box('ask'+i,'Продати за',n.asks?.[g.id]??g.price)+box('bid'+i,'Купити до',n.bids?.[g.id]??g.price)+
  box('goal'+i,'Мінімальний запас',n.targets?.[g.id]??0)+'</div>').join(''),()=>{
   const asks={},bids={},targets={};
   goods.forEach((g,i)=>{asks[g.id]=read('ask'+i);bids[g.id]=read('bid'+i);targets[g.id]=read('goal'+i);
    check(asks[g.id]>0&&bids[g.id]>0,'Ціни мають бути додатними.')});
   Object.assign(n,{asks,bids,targets});
  });
}
$('rules').onclick=()=>{
 const r=rules(),f=r.farm,n=current(),c=q.model?r.defaultCalendar:n.calendar;
 const names={fullCrew:'Працівників на поле',seedMin:'Мінімальний посів',seedMax:'Максимальний посів',
  baseYieldPerSeed:'Вихід з одиниці посіву',basicTools:'Базовий комплект',optimalTools:'Оптимум реманенту',
  basicGain:'Приріст до базового рівня',furtherGain:'Далі за 1 комплект',wearPerCycle:'Знос за збір, частка 0–1',
  rentCap:'Максимальна рента, частка 0–1',milkPerDay:'Від голови на добу',meatPerHead:'Від голови при забої'};
 const rc=q.setup.catalog.recipes.find(x=>x.id===n.recipe);
 const outputs=rc&&!isFamily()?Object.keys(rc.outputs):[];
 openDialog('Коефіцієнти й календар',
  '<p>Спільні параметри цього досліду діють на всі відповідні об’єкти. Початковий світ у файлі залишиться без змін.</p>'+
  '<div class="dialoggrid"><label>Вплив реманенту<select id="curve">'+opt('TwoStage','Два етапи',f.toolCurve==='TwoStage')+opt('Linear','Лінійний',f.toolCurve==='Linear')+'</select></label>'+
  '<label>База ренти<select id="tax">'+opt('Gross','Весь урожай',f.rentBasis==='Gross')+opt('AfterSeed','Після відрахування посіву',f.rentBasis==='AfterSeed')+'</select></label></div>'+
  '<p class="hint">Два етапи дають окремий приріст до базового комплекту і після нього. Лінійний варіант зберігає крайні значення. Врожай дорівнює посіву × вихід з реманентом × вода × ефективність × частка потрібних працівників (до 1).</p>'+
  '<p><label><input id="allowSlaughter" type="checkbox" '+(f.allowSlaughter?'checked':'')+'> Дозволити забій худоби, коли бракує їжі</label></p>'+
  '<div class="dialoggrid">'+box('ration','Пайків на людину на добу',r.rationPerDay)+box('period','Стандартний цикл полів, діб',r.cycleDays)+
  Object.entries(names).map(([key,name])=>box(key,name,f[key])).join('')+'</div>'+
  '<h3>Час, логістика й базові ціни</h3><div class="dialoggrid">'+box('step','Крок, год (дільник 24)',r.stepHours)+box('speed','Швидкість, км/год',r.speedKmH)+box('load','Вантаж на караван',r.load)+
  q.setup.catalog.goods.map((g,i)=>box('price'+i,g.name+' · ціна',g.price)).join('')+'</div>'+
  (!isEstate()?'<h3>Календар · '+esc(q.model?'усі поля':n.name)+'</h3><p><label><input type="checkbox" id="ownDates" '+(c?'checked':'')+'> Календар із заданими датами</label></p>'+
   '<div id="dates" '+(c?'':'hidden')+'><div class="dialoggrid">'+box('periodDays','Період, діб',c?.periodDays??r.cycleDays)+
   box('sow','Дні посіву через кому',c?.sowDays.join(',')??1,'text')+box('harvest','Дні збору через кому',c?.harvestDays.join(',')??r.cycleDays,'text')+'</div></div>':'')+
  (outputs.length?'<h3>'+esc(rc.name)+'</h3><div class="dialoggrid">'+box('duration','Тривалість партії, год',rc.cycleHours)+
   outputs.map((g,i)=>box('yield'+i,good(g)+' на працівника',rc.outputs[g])).join('')+'</div>':'')+
  '<p class="hint">Зміна календаря не масштабує запаси чи врожайність. Налаштування села мають пріоритет над стандартним циклом.</p>',
  ()=>{
    const nf={...f,toolCurve:$('curve').value,rentBasis:$('tax').value,allowSlaughter:$('allowSlaughter').checked};
    const step=read('step'),speed=read('speed'),load=read('load'),prices=q.setup.catalog.goods.map((g,i)=>read('price'+i));
    check(Number.isInteger(step)&&step>0&&24%step===0&&speed>0&&load>0&&prices.every(p=>p>0),'Перевірте тривалість кроку, ціни й параметри логістики.');
    for(const key in names)nf[key]=read(key);
    const days=read('period'),ration=read('ration');
    check(Number.isInteger(days)&&days>=2&&days<=3650&&ration>0,'Перевірте період та раціон.');
    check(nf.rentCap<=1&&nf.wearPerCycle<=1&&nf.seedMin>0&&nf.seedMax>=nf.seedMin&&nf.basicTools>0&&nf.optimalTools>=nf.basicTools&&Number.isInteger(nf.fullCrew)&&nf.fullCrew>=nf.minPeople&&nf.fullCrew<=nf.maxPeople&&nf.baseYieldPerSeed>0,'Перевірте діапазони коефіцієнтів.');
    const selectedFamilies=q.model?[templates().household]:q.setup.scenario.sites.flatMap(s=>s.fields);
    const invalid=selectedFamilies.some(h=>h.sown&&!(h.sown>=nf.seedMin&&h.sown<=nf.seedMax));
    check(!invalid,'Спершу змініть початковий посів родин, які виходять за нові межі.');
    const dates=k=>val(k).split(',').map(Number);
    const cal=$('ownDates')?.checked?{periodDays:read('periodDays'),sowDays:dates('sow'),harvestDays:dates('harvest')}:null;
    if(outputs.length){
     const delay=read('duration'),out=outputs.map((g,i)=>read('yield'+i));
     check(Number.isInteger(delay)&&delay>0&&out.some(x=>x>0),'Перевірте тривалість і випуск.');
     rc.cycleHours=delay;outputs.forEach((g,i)=>rc.outputs[g]=out[i]);
    }
    if(step!==r.stepHours)unpin();
    q.setup.catalog.goods.forEach((g,i)=>g.price=prices[i]);
    Object.assign(r,{stepHours:step,speedKmH:speed,load,cycleDays:days,rationPerDay:ration,farm:nf});
    if(!isEstate()){if(q.model)r.defaultCalendar=cal;else n.calendar=cal}
  });
 if($('ownDates'))$('ownDates').onchange=()=>{$('dates').hidden=!$('ownDates').checked};
};
$('help').onclick=()=>openDialog('Як читати дослід',
 '<p>Шаблони описують будь-яку родину, село чи маєток. Усі три рівні використовують одну модель. Почніть з однієї родини. Змініть воду або кількість людей, і графік перерахується з нульової години. Зафіксуйте варіант А, щоб порівняти його з наступними змінами за той самий час.</p>'+
 '<h3>Окремо</h3><p>Родина працює з одним скінченним складом. У шаблоні стартові запаси задаються як умови досліду. При виборі конкретної родини початкова їжа береться за часткою людей, реманент за часткою полів. Рента йде пасивним одержувачам. Село зберігає всі родини й виробництво. Маєток може враховувати ренту сіл. Торги вимкнені.</p>'+
 '<h3>У зв’язці</h3><p>Працює весь вибраний граф зі спільним складом кожного села. Внесок однієї родини видно окремо. Для побудови свого світу відкрийте граф, налаштуйте його й натисніть «Дослідити ↗». Передаються початкові умови.</p>'+
 '<h3>Використання моделі</h3><p>Змініть назву у верхньому полі. «Зберегти модель» створює файл без карти. Щоб перенести його в обраний світ, натисніть «Модель» у редакторі графа, завантажте файл і виберіть, що застосувати. «Граф світу» тут будує приклад з шаблонів.</p>'+
 '<h3>Самозабезпечення</h3><p>Оцінюйте повні цикли. Сальдо показує, чи вистачає регулярного виробництва і ренти після покриття потреб. Навіть при додатному сальдо можливий голод до збору. Нестача означає пайки, які не були видані вчасно.</p>'+
 '<p>Кнопки часу й повзунок переглядають обчислені кроки. На останньому кроці «Повтор» повертає до початку. Файл JSON зберігає налаштування, CSV містить вимірювання за кроками.</p>');


function stat(title,v,note,cl=''){
 return '<div class="stat"><span>'+esc(title)+'</span><strong class="'+cl+'">'+esc(v)+'</strong><small>'+esc(note)+'</small></div>';
}
function line(title,v,cl=''){
 return '<div class="line"><span>'+esc(title)+'</span><strong class="'+cl+'">'+esc(v)+'</strong></div>';
}
function table(headers,rows){
 return '<div class="scroller"><table><thead><tr>'+headers.map(t=>'<th>'+esc(t)+'</th>').join('')+'</tr></thead><tbody>'+
 rows.map(row=>'<tr>'+row.map(t=>'<td>'+esc(t)+'</td>').join('')+'</tr>').join('')+'</tbody></table></div>';
}
const labels={harvest:'Зібрано',rent:'Сплачено ренту',rentIn:'Отримано ренту',sow:'Видано на посів',wear:'Знос',deficit:'Не видано',
 eat:'Спожито',dispatch:'Продано',order:'Куплено',delivery:'Доставлено',input:'Сировина',produce:'Вироблено',livestock:'Від худоби',slaughter:'Забій'};
function kindOf(e){
 return e.site===q.site?e.kind:e.kind==='rent'?'rentIn':'order';
}
function sumBetween(start,end){
 const list=run.points;
 const total={harvest:0,livestock:0,slaughter:0,rent:0,rentIn:0,sow:0,eat:0,deficit:0,spent:0,produce:0,input:0,wear:0,
  dispatch:0,delivery:0,bought:0,sold:0,made:0};
 const events=[];
 for(let i=start+1;i<=end;i++){
  const p=list[i].sample;
  total.spent+=p.seedUsed;
  for(const e of p.events){
   const action=kindOf(e);
   if(e.good===rules().food&&action in total)total[action]+=e.amount;
   if(e.good===rules().tools&&action==='produce')total.made+=e.amount;
   if(action==='wear')total.wear+=e.amount;
   if(action==='order')total.bought+=e.money;
   if(action==='dispatch')total.sold+=e.money;
   events.push(e);
  }
 }
 return {...total,events,balance:list[end].balance-list[start].balance};
}
function details(){
 const mode=$('interval').value,step=rules().stepHours;
 selected('[data-view]','view',view);
 const size=run.periodDays*24/step;
 const end=mode==='period'?Math.floor(pos/size)*size:pos;
 if(!end)return put('body','<p class="hint">'+(mode==='period'?'Ще немає завершеного циклу.':'Початковий стан. Перейдіть до наступного кроку.')+'</p>');
 const start=mode==='period'?end-size:mode==='day'?Math.max(0,pos-24/step):0;
 const d=sumBetween(start,end);
 const a=run.points[end].sample;
 const range='Години '+(start*step)+'–'+a.hour+'. ';
 const share=isFamily()&&q.linked?'Спільні раціони й недоїдання розподілені для звіту за кількістю людей, рента за внеском у врожай. ':'';
 const tag=' пайк.';
 const pair=(left,right,caption)=>'<div class="columns"><div>'+left+'</div><div>'+right+'</div></div><p class="caption">'+esc(range+caption)+'</p>';
 if(view==='log'){
  const rows=d.events.slice().reverse().map(e=>{
   const other=e.site===q.site?e.other:e.site;
   return [e.hour,labels[kindOf(e)]||kindOf(e),other?fName(other):'—',good(e.good),num(e.amount),e.money?num(e.money):'—'];
  });
  put('body',rows.length?table(['Година','Подія','Інша сторона','Товар','Кількість','Срібло'],rows):'<p class="hint">У цьому проміжку подій не було.</p>');
  return;
 }
 if(view==='compare'&&ref){
  const prev=ref.run.points[end],orig=ref.run.points[start],now=run.points[end];
  const rows=[];
  function compare(label,x,y){rows.push([label,num(x),num(y),sign(y-x)])}
  compare('Сальдо за проміжок',prev.balance-orig.balance,now.balance-run.points[start].balance);
  compare('Не видано',prev.shortage-orig.shortage,now.shortage-run.points[start].shortage);
  for(const key of ['food','tools','sown','fund','cattle','coins']){
   if(key==='coins'&&isFamily())continue;
   compare(({food:'Склад їжі',tools:'Реманент',sown:'Посів',fund:'Посівний фонд',cattle:'Худоба',coins:'Срібло'})[key],prev.sample[key],a[key]);
  }
  put('body',table(['Показник','А · зразок','Б · поточний','Зміна'],rows)+
   '<div class="head"><p class="caption">'+esc(range)+'Запаси показано на кінець проміжку.</p><button class="text" id="restoreA">Відновити параметри А</button></div>');
  $('restoreA').onclick=()=>{q=clone(ref.q);refresh(true)};
  return;
 }
 if(view==='balance'){
  const regular=d.harvest+d.livestock+d.rentIn+d.produce;
  const need=d.eat+d.deficit;
  const earned=regular-d.spent-d.rent-d.input;
  put('body',pair(
    line('Регулярні надходження',num(regular))+
    line('Рента, насіння врожаю й сировина','−'+num(d.rent+d.spent+d.input))+
    line('Потреба в їжі','−'+num(need))+
    line('Сальдо',sign(d.balance)+tag,color(d.balance)),
    line('Покриття потреби',need?num(100*earned/need)+' %':'—')+
    line('Забій худоби поза сальдо',num(d.slaughter))+
    line('Невидані пайки',num(d.deficit),d.deficit?'minus':'')+
    line('Насіння зібраних полів',num(d.spent)),
    'Сальдо враховує повну потребу, навіть якщо їжі забракло. Початковий склад, торгівля та разовий забій у нього не входять. Насіння враховано один раз при зборі.'+
    (end%size||start%size?' Проміжок охоплює неповний цикл.':'')));
  return;
 }
 if(isFamily()){
  put('body',pair('<h3>Родина → село</h3>'+
    line('Валовий урожай',num(d.harvest)+tag)+line('Надої за період',num(d.livestock))+
    line('Від забою',num(d.slaughter))+line('Із урожаю пішло на ренту',num(d.rent)),
    '<h3>Село → родина</h3>'+line('Видано на харчування',num(d.eat)+' із '+num(d.eat+d.deficit))+
    line('Видано на посів',num(d.sow))+line('Знос реманенту',num(d.wear))+
    line('У фонді села зараз',num(a.fund)),
    share+'Стартовий посів уже на полі. Ренту сплачує село. Реманент і вільна їжа належать селу.'));
 }else{
  put('body',pair(
    '<h3>Їжа й забезпечення</h3>'+line(isEstate()?'Надійшло ренти':'Врожай і продукція худоби',num(isEstate()?d.rentIn:d.harvest+d.livestock))+
    line(isEstate()?'Харчування':'Сплачено ренти',num(isEstate()?d.eat:d.rent))+
    line(isEstate()?'Нестача':'Видано раціонів',num(isEstate()?d.deficit:d.eat))+
    line('Доставлено їжі / продано',num(d.delivery)+' / '+num(d.dispatch)),
    '<h3>Ремесло й ринок</h3>'+line('Вироблено реманенту',num(d.made))+
    line('Доступно для ремесла, осіб',num(a.spare))+
    line('Виручка / витрати',num(d.sold)+' / '+num(d.bought))+
    line('Срібло на кінець',num(a.coins)),
    'Оплата відбувається в момент угоди. Їжа потрапляє на склад після доставки.'));
 }
}
function render(){
 const p=point(),a=p.sample,d=sumBetween(0,pos);
 const last=p.lastPeriod;
 const state=last==null?'Цикл ще триває':p.lastPeriodShortage?'Бракувало їжі':last<0?'Витрата запасу':last>0?'Є надлишок':'Покрито потребу';
 const n=current(),single=isFamily()&&!q.linked;
 const what=single?'Село обслуговує лише цю родину. Воно збирає врожай, сплачує ренту й повертає раціони та насіння.':
   q.linked?'Увесь світ · '+run.sites+' об’єктів. '+(isFamily()?'Родин у селі — '+run.fields+'. Внесок родини показано окремо від складу села.':'Реальні склади, виробництво і зв’язки світу.'):
   isEstate()?(q.rentSources?'Села збирають врожай і сплачують ренту. Ремесла діють, торгівлю вимкнено.':'Лише власні ресурси, населення й виробництво. Без ренти та торгівлі.'):'Усі родини й майстерня села. Рента відраховується без обміну з сусідами.';
 txt('context',q.model?(single?'Запаси й вплив тут лише для перевірки. У світ переносяться правила та шаблони.':
   q.linked?'У зв’язці діють обидва шаблони поселень. Усі родини села створені за шаблоном господарства.':
   isEstate()?what:'Жителів у селі — '+num(a.people)+'. Село сплачує ренту без зовнішньої торгівлі.'):what);
 const share=(q.model?q.trial.influence:Object.values(n.influence??{}).reduce((x,y)=>x+y,0))*rules().farm.rentCap;
 put('totals',stat('Сальдо останнього циклу',sign(last),state, last==null?'':p.lastPeriodShortage?'minus':color(last))+
   stat(isEstate()?'Отримана рента':'Урожай від початку',num(isEstate()?d.rentIn:d.harvest),isEstate()?'пайків від початку':'Рента '+num(d.rent)+' · '+num(share*100)+(rules().farm.rentBasis==='AfterSeed'?' % після посіву':' % збору'))+
   stat(isFamily()?'Запас села':'Вільна їжа',num(a.food),'На старті '+num(run.initialFood))+
   stat('Невидані пайки',num(p.shortage),num(d.eat)+' з '+num(d.eat+d.deficit)+' видано',p.shortage?'minus':''));
 txt('step','+'+rules().stepHours+' год');txt('cycle','+'+run.periodDays+' діб');
 $('seek').max=run.points.length-1;$('seek').value=pos;
 txt('clock',moment(a.hour));
 txt('play',timer?'Ⅱ Пауза':pos===run.points.length-1?'▶ Повтор':'▶ Пуск');
 for(const name of ['step','cycle','day'])$(name).disabled=pos===run.points.length-1;
 $('begin').disabled=pos===0;
 draw();details();
}
function value(p){return p[metric]??p.sample[metric]}
function draw(){
 const svg=$('plot'),W=svg.clientWidth,H=svg.clientHeight;
 if(!run||!W||!H)return;
 const data=run.points,prev=ref?.run.points,N=data.length-1;
 const amounts=data.map(value).concat(prev?prev.map(value):[]);
 const lo=Math.min(0,...amounts),hi=Math.max(1,...amounts);
 const step=(hi-lo)/4;
 const power=10**Math.floor(Math.log10(step));
 const tick=power*[1,2,2.5,5,10].find(k=>k*power>=step);
 const top=Math.ceil(hi/tick)*tick,bottom=Math.floor(lo/tick)*tick;
 const L=46,R=W-14,T=14,B=H-26;
 const x=i=>L+(R-L)*i/N,y=v=>B-(B-T)*(v-bottom)/(top-bottom);
 axis={x,y,L,R,N};
 let content='<defs><linearGradient id="fill" x1="0" x2="0" y1="0" y2="1"><stop offset="0%" stop-color="#408969" stop-opacity=".21"/><stop offset="100%" stop-color="#408969" stop-opacity=".025"/></linearGradient></defs>';
 for(let j=0;j<=Math.round((top-bottom)/tick);j++){
  const t=bottom+j*tick,Y=y(t);
  content+='<path stroke="'+(Math.abs(t)<1e-9?'#a3b5a7':'#e2e7df')+'" d="M'+L+' '+Y+'H'+R+'"/><text x="'+(L-8)+'" y="'+(Y+4)+'" text-anchor="end">'+esc(Math.abs(t)>9999?num(t/1000)+'к':num(t))+'</text>';
 }
 const labels=Math.max(2,Math.min(q.days,8,Math.floor(W/82)));
 for(let j=0;j<=labels;j++){
  const day=Math.round(q.days*j/labels);
  content+='<text x="'+x(N*day/q.days)+'" y="'+(H-5)+'" text-anchor="middle">'+day+'</text>';
 }
 function path(points){
  let s='M'+L+' '+y(value(points[0]));
  for(let i=1;i<=N;i++)if(value(points[i])!==value(points[i-1]))s+='H'+x(i).toFixed(2)+'V'+y(value(points[i])).toFixed(2);
  return s+'H'+R;
 }
 const line=path(data);
 content+='<path d="'+line+'V'+y(0)+'H'+L+'Z" fill="url(#fill)"/>';
 const marks=[];
 for(let i=1;i<data.length;i++)if(data[i].sample.events.some(e=>e.kind==='harvest'||e.kind==='rent'&&e.other===q.site))marks.push(i);
 if(marks.length<=55)for(const i of marks)content+='<path stroke="#b58b46" stroke-width="1.2" stroke-dasharray="3 4" d="M'+x(i)+' '+T+'V'+B+'"/><circle cx="'+x(i)+'" cy="'+(T-4)+'" r="3" fill="#bb8837"/>';
 content+='<path d="'+line+'" stroke="#166f53" fill="none" stroke-width="2.3" stroke-linejoin="round"/>';
 if(prev)content+='<path d="'+path(prev)+'" stroke="#b26b20" fill="none" stroke-width="2" stroke-dasharray="6 4"/>';
 const X=x(pos),Y=y(value(point()));
 content+='<path stroke="#204738" d="M'+X+' '+T+'V'+B+'"/><circle cx="'+X+'" cy="'+Y+'" r="5" stroke="white" stroke-width="2" fill="#17523f"/>';
 put('plot',content);
 txt('reading',num(value(point())));
 const scope=q.linked?'У зв’язці':'Окремо';
 const shared=isFamily()&&['food','fund','tools'].includes(metric);
 put('legend','<b>'+(ref?'Б · ':'')+scope+(shared?' · склад села':'')+'</b>'+
  (ref?'<b class="old">А · '+(ref.q.linked?'у зв’язці':'окремо')+' · '+num(value(prev[pos]))+'</b>':'')+
  (marks.length&&marks.length<=55?'<span style="color:#986b2c">● '+(isEstate()?'Рента':'Збір урожаю')+'</span>':'')+'<span>Час, доби</span>');
}
function plotIndex(e){
 const left=$('plot').getBoundingClientRect().left;
 return Math.max(0,Math.min(axis.N,Math.round((e.clientX-left-axis.L)*axis.N/(axis.R-axis.L))));
}
$('plot').onpointermove=e=>{
 if(!axis||!run)return;
 const i=plotIndex(e),p=run.points[i],t=$('tooltip');
 t.hidden=false;t.textContent=moment(p.sample.hour)+' · '+num(value(p))+(ref?'\nА · '+num(value(ref.run.points[i])):'');
 t.style.left=Math.max(0,Math.min(axis.x(i)+10,axis.R-t.offsetWidth))+'px';
 t.style.top=Math.max(1,axis.y(value(p))-t.offsetHeight-9)+'px';
};
$('plot').onpointerleave=()=>$('tooltip').hidden=true;
$('plot').onclick=e=>{if(axis&&run&&!$('seek').disabled)go(plotIndex(e))};
new ResizeObserver(()=>{if(run&&!$('seek').disabled)draw()}).observe($('plot'));


function go(index,auto=false){
 if(!auto)stop();
 pos=Math.max(0,Math.min(index,run.points.length-1));
 if(pos===run.points.length-1)stop();
 render();
}
$('play').onclick=()=>{
 if(timer){stop();render();return}
 if(pos===run.points.length-1)pos=0;
 timer=setInterval(()=>go(pos+1,true),220);render();
};
$('seek').oninput=e=>go(+e.target.value);
$('begin').onclick=()=>go(0);
$('step').onclick=()=>go(pos+1);
$('day').onclick=()=>go(pos+24/rules().stepHours);
$('cycle').onclick=()=>go(pos+run.periodDays*24/rules().stepHours);
$('duration').onchange=e=>{q.days=+e.target.value;unpin();refresh(false,true)};
$('metric').onchange=e=>{metric=e.target.value;draw()};
$('interval').onchange=details;
$('views').onclick=e=>{if(e.target.dataset.view&&run){view=e.target.dataset.view;details()}};
$('levels').onclick=guarded(e=>{const level=e.target.dataset.level;if(level&&level!==q.level)selectObject(level,q.site,q.field)});
$('site').onchange=guarded(e=>selectObject(q.level,e.target.value));
$('field').onchange=guarded(e=>selectObject(q.level,q.site,e.target.value));
$('alone').onclick=()=>{q.linked=false;refresh(true)};
$('linked').onclick=()=>{q.linked=true;refresh(true)};
$('reset').onclick=guarded(()=>{
 if(!confirm('Повернути всі параметри до початкових значень цього світу?'))return;
 const {level,site,field,days,linked}=q;
 q=clone(base);q.days=days;q.linked=linked;
 if(q.model)q.level=level;else if(eligible(level).length)configure(level,site,field);
 unpin();refresh(true,true);
});
$('pin').onclick=()=>{
 if(ref)unpin();
 else{
  ref={run,q:clone(q)};
  txt('pin','Зняти A');
  document.querySelector('[data-view="compare"]').hidden=false;
 }
 render();
};
function download(file,text,type){
 const a=document.createElement('a'),url=URL.createObjectURL(new Blob([text],{type}));
 a.href=url;a.download=file;a.click();setTimeout(()=>URL.revokeObjectURL(url),1500);
}
$('modelName').onchange=()=>{q.name=$('modelName').value.trim()||q.name;$('modelName').value=q.name};
$('save').onclick=()=>download(q.model?q.name+'.economy.json':'Economy-'+q.level+'.json',JSON.stringify(q.model?profile():q,null,2),'application/json');
$('standard').onclick=guarded(async()=>openModel(await api(null,null,'/api/model')));
$('csv').onclick=()=>{
 const keys=['hour','people','sown','cattle','food','tools','fund','coins','spare','seedUsed'];
 const flows=['harvest','rent','rentIn','livestock','slaughter','eat','deficit','sow','wear','made','delivery','dispatch','sold','bought'];
 const rows=[['Година','Людей','Посів','Худоба','Склад їжі','Склад реманенту','Фонд','Срібло поселення','Вільні руки села або маєтку','Використано насіння','Сальдо накопичене','Брак накопичений','Сальдо останнього циклу','Урожай','Сплачено ренти','Отримано ренти','Від худоби','Забій','Спожито','Не видано','Посіяно','Знос','Вироблено реманенту','Доставлено їжі','Продано їжі','Виручка','Витрати']];
 run.points.forEach((p,i)=>{
  const delta=sumBetween(Math.max(i-1,0),i);
  rows.push([...keys.map(k=>p.sample[k]),p.balance,p.shortage,p.lastPeriod,...flows.map(k=>delta[k])]);
 });
 download('Economy-'+q.level+'.csv','\uFEFF'+rows.map(row=>row.map(v=>String(v??'').replace('.',',')).join(';')).join('\r\n'),'text/csv;charset=UTF-8');
};
$('world').onclick=guarded(async()=>{
 stop();const source=q.model?await api(profile(),null,'/api/model/example'):q.setup;sessionStorage.setItem('study-world',JSON.stringify(source));
 check(window.open('/#from-study','_blank'),'Дозвольте відкриття вкладки для редактора графів.');
});
$('load').onclick=()=>$('file').click();
$('file').onchange=guarded(async()=>{
 const file=$('file').files[0];$('file').value='';if(!file)return;
 const input=JSON.parse(await file.text());
 if(input.modules)throw Error('Оберіть початкові умови. Для збереження під час симуляції відкрийте граф і натисніть «Дослідити ↗».');
 if(input.format==='economy.model'){await api(input,null,'/api/model/example');openModel(input)}
 else install(input.scenario||input.setup?input:{catalog:base.setup.catalog,scenario:input});
});
guarded(async()=>{
 const imported=location.hash==='#from-graph'&&sessionStorage.getItem('graph-setup');
 if(imported)install(JSON.parse(imported));else openModel(await api(null,null,'/api/model'));
})();
