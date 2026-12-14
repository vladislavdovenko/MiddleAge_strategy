'use strict';
const $ = id => document.getElementById(id);
const esc = value => String(value??'').replace(/[&<>"']/g,ch=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[ch]));
const html = (id,text) => $(id).innerHTML=text;
const num = n => (n??0).toLocaleString('uk-UA',{maximumFractionDigits:3});
const option = (v,t,on=false)=>`<option value="${esc(v)}" ${on?'selected':''}>${esc(t)}</option>`;
const button = (k,v,title,cl='')=>`<button class="${cl}" data-${k}="${esc(v)}">${esc(title)}</button>`;
const field=(k,title,v,type='number')=>`<label>${esc(title)}<input id="f-${k}" value="${esc(v)}" type="${type}" ${type==='number'?'min="0" step="any"':''}></label>`;
const val=k=>$('f-'+k).value;
function number(k){if(val(k)===''||!Number.isFinite(+val(k)))throw Error('Заповніть усі числові поля.');return +val(k)}
const check = (x,why)=>{if(!x)throw Error(why)};
const wrap = s=>'<div class="fields">'+s+'</div>';
const row=(title,v)=>`<div class="row"><span>${esc(title)}</span><strong>${esc(v)}</strong></div>`;
const graphHelp={trade:'Доступ між ринками',ownership:'Підлеглий → власник',roads:'Відстань · складність'};
const logs={harvest:'Врожай',rent:'Рента',sow:'Посів',wear:'Знос',deficit:'Не видано',eat:'Спожито',dispatch:'Відправлено',delivery:'Доставлено',input:'Витрачено',produce:'Вироблено',livestock:'Від худоби',slaughter:'Забій'};
const palette=['#306953','#99572e','#345e85','#72537e','#675747'];
let presets=[],setup,save,markets,state,selected='',edge=-1,layer='trade',pane='balance',drag,linkFrom=null;
let busy=false,playing=false,zoom=1,action,center=[500,285],dirty=false;
const site=id=>setup.scenario.sites.find(n=>n.id===id);
const title=id=>site(id)?.name??id;
const kind=id=>setup.catalog.types.find(t=>t.id===id);
const acct=id=>state.accounts.find(a=>a.id===id);
const market=id=>markets.find(a=>a.site===id);
const goods=id=>setup.catalog.goods.find(g=>g.id===id)?.name??id;
const running=()=>state?.hour>0;
function tell(t,bad=false){$('message').textContent=t;$('message').className=bad?'bad':''}
async function api(url,body){
 const res=await fetch('/api/'+url,body?{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)}:{});
 const raw=await res.text();let data;
 try{data=JSON.parse(raw)}catch{throw Error('Перевірте структуру даних або підключення до Economy Lab ('+res.status+').')}
 if(!res.ok)throw Error(data.error||'Невірний формат даних.');
 return data;
}
async function execute(input,steps=0,msg=''){
 if(busy)return;
 busy=true;
 try{
   const r=await api('run',{...input,steps});
   save=r.save;markets=r.markets;state=save.modules[0].state;setup=state.setup;
   if(!site(selected))selected=setup.scenario.sites[0]?.id||'';
   if(steps){linkFrom=null;dirty=true}
   render();
   tell(msg||(running()?'Стан світу можна зберегти. Щоб змінити початкові умови, поверніться до початку.':'Редактор світу · Оберіть шар і створіть зв’язок між двома об’єктами.'));
 }finally{busy=false}
}
function guard(fn){return async (...args)=>{try{await fn(...args)}catch(err){stop();tell(err.message,true)}}}
async function modify(update,msg){
 check(!running()&&!busy,'Зупиніть відтворення й поверніться до початку.');
 const draft=structuredClone(setup);
 update(draft);
 await execute({setup:draft},0,msg||'Зміни застосовано.');
 dirty=true;
}
function stop(){playing=false;$('play').textContent='▷ Пуск'}
function editOnly(){if(running()||busy){tell('Редагування доступне в початковому стані.',true);return false}return true}
function openDialog(title,body,fn){
 stop();$('modalTitle').textContent=title;html('body',body);$('dialogError').textContent='';
 action=fn;$('modal').showModal();
}
$('close').onclick=()=>$('modal').close();
$('apply').onclick=async()=>{
 $('apply').disabled=true;
 try{await action();$('modal').close()}catch(err){$('dialogError').textContent=err.message}finally{$('apply').disabled=false}
};
function fieldsForNode(type,id){
 if(!type.households)return [];
 return [{id:id+'-1',people:setup.catalog.rules.farm.fullCrew,sown:setup.catalog.rules.farm.seedMax,water:1,efficiency:1,cattle:0}];
}
function fresh(type){
 const n=setup.scenario.sites.length;
 let key=n+1;while(site('s'+key))key++;
 return {id:'s'+key,name:type.name+' '+key,type:type.id,x:135+(n%4)*245,y:90+(Math.floor(n/4)%3)*185,
  population:0,fields:fieldsForNode(type,'s'+key),stock:{},coins:0,wagons:1,reserveDays:setup.catalog.rules.cycleDays,
  recipe:null,workers:0,influence:{}};
}
async function editSite(add=false){
 if(!editOnly())return;
 let n=add?fresh(kind($('kind').value)):site(selected);
 if(add&&setup.catalog.templates)n=await api('model/site',{setup,site:n});
 const t=kind(n.type),cat=setup.catalog;
 let form=wrap(field('name','Назва',n.name,'text')+field('coins','Срібло',n.coins)+field('wagons','Каравани',n.wagons)+field('reserve','Запас їжі, діб',n.reserveDays)+
    cat.goods.map((g,i)=>field('stock'+i,g.name,n.stock[g.id]??0)).join(''));
 if(t.households){
   const h=n.fields[0]||fieldsForNode(t,n.id)[0];
   form+='<h3>Господарства</h3><p class="small">Кількість змінює склад села. Щоб замінити параметри всіх родин, відмітьте прапорець.</p>'+
   wrap(field('count','Кількість',n.fields.length)+field('people','Людей у родині',h.people)+field('seed','Посів на поле',h.sown)+field('water','Вологість',h.water)+field('eff','Ефективність',h.efficiency)+field('cattle','Худоба на родину',h.cattle))+
   `<p><label><input id="replace" type="checkbox" ${add?'checked':''}> Застосувати до всіх господарств</label></p>`;
   const cal=n.calendar;
   form+='<details '+(cal?'open':'')+'><summary>Календар полів</summary>'+
     '<p><label><input id="localCalendar" type="checkbox" '+(cal?'checked':'')+'> Окремий розклад для цього села</label></p>'+
     '<div id="localDates" '+(cal?'':'hidden')+'><p class="small">Події відбуваються наприкінці вказаних діб. Для кількох зборів запишіть дні через кому, наприклад посів 1, 9 і збір 6, 15 у періоді 16 діб.</p>'+
     wrap(field('period','Період, діб',cal?.periodDays??cat.rules.defaultCalendar?.periodDays??cat.rules.cycleDays)+field('sowDays','Дні посіву',cal?.sowDays?.join(', ')??cat.rules.defaultCalendar?.sowDays.join(', ')??1,'text')+field('harvestDays','Дні збору',cal?.harvestDays?.join(', ')??cat.rules.defaultCalendar?.harvestDays.join(', ')??cat.rules.cycleDays,'text'))+
     '</div></details>';
 }else form+=wrap(field('pop','Населення',n.population));
 const recipes=cat.recipes.filter(r=>t.recipes.includes(r.id));
 if(recipes.length)form+='<h3>Майстерня</h3>'+wrap('<label>Робота<select id="recipe">'+option('','Вимкнено')+recipes.map(r=>option(r.id,r.name,n.recipe===r.id)).join('')+'</select></label>'+field('workers','Призначено працівників',n.workers));
 const owners=setup.scenario.sites.filter(o=>kind(o.type).collectsRent&&o.id!==n.id);
 if(t.households&&owners.length)form+='<h3>Частки впливу для ренти</h3><p class="small">Сума до 1. Власність редагується окремо на графі.</p>'+wrap(owners.map((o,i)=>field('inf'+i,o.name,n.influence?.[o.id]??0)).join(''));
 form+='<details><summary>Цільові запаси та ціни</summary><p class="small">Ціль задає мінімальний запас. Вищу норму харчування або реманенту буде збережено.</p>'+cat.goods.map((g,i)=>'<h3>'+esc(g.name)+'</h3>'+wrap(field('target'+i,'Ціль',n.targets?.[g.id]??0)+field('ask'+i,'Продаж',n.asks?.[g.id]??g.price)+field('bid'+i,'Купівля до',n.bids?.[g.id]??g.price))).join('')+'</details>';
 openDialog((add?'Створити · ':'Властивості · ')+t.name,form,async()=>{
   const obj=structuredClone(n);
   Object.assign(obj,{name:val('name').trim(),coins:number('coins'),wagons:number('wagons'),reserveDays:number('reserve')});
   if(t.households){
     const days=k=>val(k).split(',').map(x=>Number(x.trim()));
     obj.calendar=$('localCalendar').checked?{periodDays:number('period'),sowDays:days('sowDays'),harvestDays:days('harvestDays')}:null;
     const count=number('count');check(Number.isInteger(count)&&count>=0&&count<=20000,'Перевірте кількість господарств.');
     obj.fields=Array.from({length:count},(_,i)=>{
       if(!$('replace').checked&&n.fields[i])return n.fields[i];
       return {id:n.fields[i]?.id??obj.id+'-'+(i+1),people:number('people'),sown:number('seed'),water:number('water'),efficiency:number('eff'),cattle:number('cattle')};
     });
     obj.influence=Object.fromEntries(owners.map((o,i)=>[o.id,number('inf'+i)]));
   }else obj.population=number('pop');
   if(recipes.length){obj.recipe=$('recipe').value||null;obj.workers=obj.recipe?number('workers'):0}
   obj.stock={};obj.targets={};obj.asks={};obj.bids={};
   cat.goods.forEach((g,i)=>{
     obj.stock[g.id]=number('stock'+i);
     if(number('target'+i)>0)obj.targets[g.id]=number('target'+i);
     if(number('ask'+i)!==g.price)obj.asks[g.id]=number('ask'+i);
     if(number('bid'+i)!==g.price)obj.bids[g.id]=number('bid'+i);
   });
   await modify(d=>{
     if(add)d.scenario.sites.push(obj);
     else d.scenario.sites[d.scenario.sites.findIndex(s=>s.id===obj.id)]=obj;
   });
   selected=obj.id;edge=-1;linkFrom=null;render();
 });
 if(t.households)$('localCalendar').onchange=()=>{$('localDates').hidden=!$('localCalendar').checked};
}
function editFamily(){
 if(!editOnly())return;
 const n=site(selected);
 const h=n.fields;
 openDialog('Господарства · '+n.name,'<label>Родина<select id="family">'+h.map((o,i)=>option(i,o.id)).join('')+'</select></label><div id="one"></div>',async()=>{
    const i=+$('family').value;
    await modify(d=>Object.assign(d.scenario.sites.find(v=>v.id===n.id).fields[i],
      {people:number('members'),sown:number('sown'),water:number('humidity'),efficiency:number('productivity'),cattle:number('heads')}));
 });
 $('family').onchange=()=>{
    const f=h[+$('family').value];
    html('one',wrap(field('members','Людей',f.people)+field('sown','Посів',f.sown)+field('humidity','Вологість',f.water)+field('productivity','Ефективність',f.efficiency)+field('heads','Худоба',f.cattle)));
 };
 $('family').onchange();
}
function editCycles(){
 if(!editOnly())return;
 const {rules,recipes}=setup.catalog;
 const calendar=rules.defaultCalendar;
 openDialog('Виробничі цикли',
   '<h3>Поля</h3><p>Першого дня село засіває вільні поля, останнього збирає врожай. Окремий розклад можна задати у властивостях села.</p>'+
   wrap(field('defaultDays','Період полів, діб',calendar?.periodDays??rules.cycleDays))+
   '<p><label><input id="commonDates" type="checkbox" '+(calendar?'checked':'')+'> Власні дати спільного календаря</label></p>'+
   '<div id="commonPlan" '+(calendar?'':'hidden')+'>'+wrap(field('commonSow','Дні посіву через кому',calendar?.sowDays.join(', ')??1,'text')+
     field('commonHarvest','Дні збору через кому',calendar?.harvestDays.join(', ')??rules.cycleDays,'text'))+'</div>'+
   '<h3>Майстерні</h3><p>Кількість сировини й продукції в рецепті задана на працівника за одну партію. Довший цикл зменшує випуск за добу.</p>'+
   wrap(recipes.map((r,i)=>field('duration'+i,r.name+', год',r.cycleHours??24)).join(''))+
   '<p class="small">Зміна періодів не змінює крок симуляції, денний раціон або добовий надій. Врожайність і знос задані на один збір.</p>',
   ()=>modify(d=>{
     const days=k=>val(k).split(',').map(v=>Number(v.trim()));
     const periodDays=number('defaultDays');
     d.catalog.rules.defaultCalendar=$('commonDates').checked
        ? {periodDays,sowDays:days('commonSow'),harvestDays:days('commonHarvest')} : null;
     if(!d.catalog.rules.defaultCalendar)d.catalog.rules.cycleDays=periodDays;
     d.catalog.recipes.forEach((r,i)=>r.cycleHours=number('duration'+i));
   }));
 $('commonDates').onchange=()=>{$('commonPlan').hidden=!$('commonDates').checked};
}
function editCatalog(){
 if(!editOnly())return;
 openDialog('Типи та правила','<p>Додайте тип, товар або рецепт. Каталог і сценарій зберігаються окремими частинами файлу світу.</p><div class="cluster"><button id="cloneType">＋ Тип на основі вибраного</button><button id="newGood">＋ Товар</button></div><p><textarea id="json" rows="18" spellcheck="false">'+esc(JSON.stringify(setup.catalog,null,2))+'</textarea></p>',async()=>{
   const c=JSON.parse($('json').value);await modify(d=>d.catalog=c);
 });
 function append(type){
   try{
    const c=JSON.parse($('json').value);
    const item=type?{...c.types.find(t=>t.id===$('kind').value),id:'type'+(c.types.length+1),name:'Новий тип'}:{id:'good'+(c.goods.length+1),name:'Новий товар',price:1};
    (type?c.types:c.goods).push(item);
    const raw=JSON.stringify(c,null,2),i=raw.indexOf(item.id);
    $('json').value=raw;$('json').focus();$('json').setSelectionRange(i,i+item.id.length);
   }catch{ $('dialogError').textContent='Завершіть редагування JSON.' }
 }
 $('cloneType').onclick=()=>append(true);$('newGood').onclick=()=>append(false);
}
const endpoints=e=>[e.a??e.subject,e.b??e.lord];
const edges=()=>setup.scenario[layer];
function editEdge(from,to,index=-1){
 if(!editOnly())return;
 const prev=edges()[index]??{km:20,difficulty:1,open:true};
 const label=title(from)+(layer==='ownership'?' → ':' ↔ ')+title(to);
 let body='<p>'+esc(label)+'</p>';
 if(layer==='roads')body+=wrap(field('km','Відстань, км',prev.km)+field('diff','Складність',prev.difficulty))+'<p><label><input type="checkbox" id="pass" '+(prev.open?'checked':'')+'> Шлях відкритий</label></p>';
 if(layer==='ownership')body+='<p>Право підпорядкування не змінює частку ренти автоматично. Вкажіть вплив у властивостях села.</p>';
 if(layer==='trade')body+='<p>Заявки стануть видимими на обох ринках. Для перевезення потрібен відкритий шлях.</p>';
 openDialog(graphHelp[layer],body,async()=>{
   const e=layer==='ownership'?{subject:from,lord:to}:{a:from,b:to};
   if(layer==='roads')Object.assign(e,{km:number('km'),difficulty:number('diff'),open:$('pass').checked});
   await modify(d=>{const list=d.scenario[layer];if(index===-1)list.push(e);else list[index]=e});
   edge=index===-1?edges().length-1:index;render();
 });
}
function pick(id){
 if(linkFrom!==null){
  if(!linkFrom){linkFrom=id;selected=id;render();tell('Виберіть другий об’єкт.');return}
  const from=linkFrom;linkFrom=null;render();
  if(from!==id)editEdge(from,id);
  return;
 }
 selected=id;edge=-1;render();
}
function coords(e){
 const g=$('graph'),p=g.createSVGPoint();p.x=e.clientX;p.y=e.clientY;
 return p.matrixTransform(g.getScreenCTM().inverse());
}
function draw(){
 const sites=setup.scenario.sites;
 const svg=$('graph');
 svg.setAttribute('viewBox',[center[0]-500/zoom,center[1]-285/zoom,1000/zoom,570/zoom].join(' '));
 svg.classList.toggle('connecting',linkFrom!==null);
 $('empty').hidden=sites.length>0;
 const colors={ownership:'#a36628',trade:'#347558',roads:'#476e8a'};
 const col=colors[layer];
 const lines=edges().map((e,i)=>{
   const [a,b]=endpoints(e).map(site),dx=b.x-a.x,dy=b.y-a.y;
   const br=Math.min(.43,1/Math.max(Math.abs(dx)/105,Math.abs(dy)/53,1));
   const path=`M${a.x} ${a.y} L${b.x-br*dx} ${b.y-br*dy}`;
   const label=layer==='roads'?num(e.km)+' км × '+num(e.difficulty)+(e.open?'':' · закрито'):'';
   const c=edge===i?'#de8122':e.open===false?'#b5ad9e':col;
   return `<g class="edge" data-edge="${i}"><path d="${path}" stroke="transparent" stroke-width="24"/><path class="path" d="${path}" stroke="${c}" stroke-width="${edge===i?5:3}" stroke-dasharray="${e.open===false?'8 10':layer==='trade'?'10 4':'none'}" ${layer==='ownership'?'marker-end="url(#arrow)"':''}/><text text-anchor="middle" x="${(a.x+b.x)/2}" y="${(a.y+b.y)/2-5}" paint-order="stroke" stroke="#f4f2e9" stroke-width="6" font-size="16" fill="${c}" font-weight="600">${esc(label)}</text></g>`;
 }).join('');
 const cards=sites.map(n=>{
   const a=acct(n.id),m=market(n.id),t=kind(n.type),x=palette[(t.level+palette.length-1)%palette.length];
   const active=selected===n.id&&edge<0,deficit=a.missingFood>0;
   return `<g role="button" tabindex="0" aria-label="${esc(n.name)}" data-node="${esc(n.id)}" class="node" transform="translate(${n.x} ${n.y})">
   <rect class="card" x="-99" y="-46" width="198" height="92" rx="10" fill="${active?'#fffae9':'#fffef9'}" stroke="${active?'#c28b31':x}" stroke-width="${active?4:2}"/>
   <rect x="-88" y="-36" width="24" height="22" rx="5" fill="${x}"/><text x="-76" y="-20" fill="white" text-anchor="middle" font-size="15" font-weight="700">${t.level}</text>
   <text x="-57" y="-20" fill="${x}" font-size="15" font-weight="600">${esc(t.name.slice(0,13))} · ${m.population}</text>
   <text x="-87" y="6" font-size="20" font-weight="700" fill="#1b4033">${esc(n.name.length>16?n.name.slice(0,15)+'…':n.name)}</text>
   <text x="-87" y="31" fill="${deficit?'#ad3f1c':'#436b59'}" font-size="14">${deficit?'Брак ':'Їжа '}${num(deficit?a.missingFood:a.stock[setup.catalog.rules.food]||0)}</text>
   <text x="87" y="31" text-anchor="end" font-size="14" fill="#885419">${num(a.money)} ср.</text></g>`;
 }).join('');
 svg.innerHTML=`<defs><marker id="arrow" markerWidth="7" markerHeight="7" refX="6" refY="3.5" orient="auto"><path d="M0 0L7 3.5L0 7Z" fill="${col}"/></marker></defs>${lines}${cards}`;
 $('legend').textContent=graphHelp[layer]+' · '+edges().length;
}
function fit(){
 const ns=setup.scenario.sites,x=ns.map(n=>n.x),y=ns.map(n=>n.y);
 if(!x.length){center=[500,285];zoom=1}
 else {
 const l=Math.min(...x),r=Math.max(...x),u=Math.min(...y),d=Math.max(...y);
 center=[(l+r)/2,(u+d)/2];zoom=Math.min(1.25,1000/(r-l+280),570/(d-u+190));
 }
 draw();
}
$('graph').onpointerdown=e=>{
 const node=e.target.closest('[data-node]'),line=e.target.closest('[data-edge]');
 if(line){edge=+line.dataset.edge;linkFrom=null;render();return}
 if(!setup||busy)return;
 if(node&&linkFrom!==null){pick(node.dataset.node);return}
 const n=node?site(node.dataset.node):null;
 drag={id:n?.id,x:n?.x,y:n?.y,p:coords(e),screen:[e.clientX,e.clientY],center:[...center],moved:false};
 $('graph').setPointerCapture(e.pointerId);
};
$('graph').onpointermove=e=>{
 if(!drag||busy)return;
 const dx=e.clientX-drag.screen[0],dy=e.clientY-drag.screen[1];
 if(!drag.moved&&Math.hypot(dx,dy)<4)return;
 drag.moved=true;
 if(drag.id){
  if(running())return;
  const n=site(drag.id),p=coords(e);
  n.x=Math.round(drag.x+p.x-drag.p.x);n.y=Math.round(drag.y+p.y-drag.p.y);dirty=true;
 }else{
  const scale=$('graph').getScreenCTM().a;
  center=[drag.center[0]-dx/scale,drag.center[1]-dy/scale];
 }
 draw();
};
$('graph').onpointerup=()=>{if(drag?.id&&!drag.moved)pick(drag.id);drag=null};
$('graph').onpointercancel=()=>drag=null;
$('graph').onkeydown=e=>{if(e.key==='Enter'&&e.target.dataset.node)pick(e.target.dataset.node)};
function inspector(){
 const editable=!running();
 if(edge>=0&&edges()[edge]){
   const e=edges()[edge],[a,b]=endpoints(e);
   html('inspect','<div class="sub">Зв’язок</div><h2>'+esc(graphHelp[layer])+'</h2>'+row(layer==='ownership'?'Підлеглий':'Початок',title(a))+row(layer==='ownership'?'Власник':'Кінець',title(b))+
    (layer==='roads'?row('Кілометри',e.km)+row('Складність',e.difficulty)+row('Рух',e.open?'Відкрито':'Закрито')+(editable?button('act','road','Змінити шлях'):''):'')+
    (editable?button('act','deleteEdge','Прибрати зв’язок','danger'):''));
   return;
 }
 const n=site(selected);
 if(!n){html('inspect','<h2>Інспектор</h2><p>Оберіть об’єкт або зв’язок на графі.</p>');return}
 const m=market(n.id),a=acct(n.id),t=kind(n.type);
 const lord=setup.scenario.ownership.find(e=>e.subject===n.id)?.lord;
 html('inspect',`<div class="sub">${esc(t.name)} · Ринок ${t.level}</div><h2>${esc(n.name)}</h2>`+
    row('Срібло',num(a.money))+row('Населення',m.population)+row('Потрібно їжі на добу',num(m.dayNeed))+
    row('Нестача за добу',num(a.missingFood))+row('Караванів зайнято',m.busyWagons+' / '+n.wagons)+
    (lord?row('Власник',title(lord)):'')+ (t.households?row('Господарства',a.fields.length)+row('Посіяно',num(a.fields.reduce((s,h)=>s+h.sown,0)))+
    row('Насіння у фонді',num(a.seedFund))+row('Худоба',a.fields.reduce((s,h)=>s+h.cattle,0)):'')+
    (m.dates?row('За календарем',n.calendar?'Власний · '+n.calendar.periodDays+' діб':'Спільний · '+(setup.catalog.rules.defaultCalendar?.periodDays??setup.catalog.rules.cycleDays)+' діб')+
      row('Посів за розкладом','через '+num(m.dates.nextSow-state.hour)+' год')+row('Збір за розкладом','через '+num(m.dates.nextHarvest-state.hour)+' год'):'')+
    (n.recipe?row('Працівників у майстерні',num(a.batch?.workers??(running()?0:Math.min(n.workers,m.freeWorkers))))+
      row('Цикл майстерні',setup.catalog.recipes.find(r=>r.id===n.recipe).cycleHours+' год')+
      (a.batch?row('Готова партія','через '+num(a.batch.due-state.hour)+' год'):running()?row('Стан','Простій'):''):'')+
    (editable?button('act','edit','Властивості об’єкта','accent')+(a.fields.length?button('act','family','Окреме господарство'):'')+button('act','remove','Видалити об’єкт','danger'):'')+
    '<h3>Ринок</h3>'+m.quotes.map(q=>row(goods(q.good),q.offer>0?'Пропонує '+num(q.offer):q.need>0?'Потрібно '+num(q.need):'Забезпечено')).join(''));
}
function ledger(){
 const s=state.accounts,c=setup.catalog;
 const table=(headers,rows,empty)=>html('ledger',rows.length?'<table><thead><tr>'+headers.map(v=>'<th>'+esc(v)+'</th>').join('')+'</tr></thead><tbody>'+rows.map(([id,...cells])=>'<tr data-select="'+esc(id)+'" class="'+(id===selected?'focus':'')+'">'+cells.map(q=>'<td>'+esc(q)+'</td>').join('')+'</tr>').join('')+'</tbody></table>':'<p style="padding:16px">'+esc(empty||'Створіть поселення для початку.')+'</p>');
 if(pane==='balance')table(['Об’єкт','Мешканці','Срібло',...c.goods.map(g=>g.name),'Посівний фонд','Брак їжі за добу'],s.map(a=>[a.id,title(a.id),market(a.id).population,num(a.money),...c.goods.map(g=>num(a.stock[g.id]||0)),num(a.seedFund),num(a.missingFood)]));
 if(pane==='market')table(['Об’єкт','Товар','У запасі','У дорозі','Ціль','Продаж','Потреба','Ціна продажу','Межа купівлі'],markets.flatMap(m=>m.quotes.map(q=>[q.site,title(q.site),goods(q.good),...[q.onHand,q.incoming,q.target,q.offer,q.need,q.ask,q.bid].map(num)])));
 if(pane==='ships')table(['Угода','Продаж → купівля','Власник каравану','Вантаж','Сплачено','Стан','Прибуття, год','Повернення, год','Шлях товару'],state.shipments.map(t=>[t.carrier,t.number,title(t.seller)+' → '+title(t.buyer),title(t.carrier),goods(t.good)+' × '+num(t.amount),num(t.paid),t.delivered?'Повернення':'Доставка',t.arrival,t.return,t.route.stops.map(title).join(' → ')]),'Рейсів зараз немає. Для угоди потрібні продавець, покупець, кошти, зв’язок між ринками, шлях і вільний караван.');
 if(pane==='events')table(['Година','Дія','Об’єкт','Інша сторона','Товар','Кількість','Срібло','Договір'],[...state.journal].reverse().map(e=>[e.site,e.hour,logs[e.kind]||e.kind,title(e.site),title(e.other)||'—',goods(e.good),num(e.amount),num(e.money),e.contract??'—']),'Подій ще немає. Зробіть перший крок.');
}
function render(){
 const r=setup.catalog.rules,sc=setup.scenario;
 $('worldName').textContent=sc.name+(setup.catalog.profileName&&setup.catalog.profileName!==sc.name?' · '+setup.catalog.profileName:'');
 $('clock').textContent=running()?`День ${Math.floor(state.hour/24)+1} · ${String(state.hour%24).padStart(2,'0')}:00`:'Початковий стан';
 $('step').textContent='+'+r.stepHours+' год';$('cycle').textContent='+'+(r.defaultCalendar?.periodDays??r.cycleDays)+' днів';
 $('totals').textContent='Населення '+num(markets.reduce((s,a)=>s+a.population,0))+'  ·  Срібло '+num(state.accounts.reduce((s,a)=>s+a.money,0))+'  ·  Рейси '+state.shipments.length;
 $('auto').checked=sc.autoTrade;
 for(const id of ['auto','add','kind','defs','cycles','link','profile'])$(id).disabled=running();
 $('link').classList.toggle('on',linkFrom!==null);
 $('link').textContent=linkFrom!==null?'Скасувати':'＋ Зв’язок';
 $('delink').hidden=edge<0||running();
 const prev=$('kind').value;
 html('kind',setup.catalog.types.map(t=>option(t.id,t.name,t.id===prev)).join(''));
 html('outline',sc.sites.map(n=>`<button data-select="${esc(n.id)}" class="${n.id===selected?'on':''}">${esc(n.name)}<span>${esc(kind(n.type).name)} · ${market(n.id).population} осіб</span></button>`).join(''));
 document.querySelectorAll('[data-layer]').forEach(e=>e.classList.toggle('active',e.dataset.layer===layer));
 document.querySelectorAll('[data-pane]').forEach(e=>e.classList.toggle('active',e.dataset.pane===pane));
 draw();inspector();ledger();
}
const loadSetup=async input=>{
 stop();await execute(input);
 edge=-1;linkFrom=null;selected=setup.scenario.sites[0]?.id||'';dirty=false;pane='balance';render();fit();
};
const canLeave=()=>!busy&&(!dirty||confirm('Замінити поточний світ? Незбережені зміни буде втрачено.'));
$('preset').onchange=guard(async()=>{
 const n=$('preset').value;
 if(!n||!canLeave()){$('preset').value='';return}
 await loadSetup({setup:presets[+n]});
});
$('new').onclick=guard(async()=>{
 if(!canLeave())return;
 const name=prompt('Назва світу','Новий світ');if(!name)return;
 await loadSetup({setup:{catalog:setup.catalog,scenario:{name,autoTrade:true,sites:[],ownership:[],trade:[],roads:[]}}});
 $('preset').value='';
});
$('save').onclick=()=>{
 stop();const url=URL.createObjectURL(new Blob([JSON.stringify(running()?save:setup,null,2)],{type:'application/json'}));
 const a=document.createElement('a');a.href=url;a.download='Economy-'+(running()?'hour-'+state.hour:'scenario')+'.json';a.click();
 setTimeout(()=>URL.revokeObjectURL(url),1000);
 tell(running()?'Експортовано стан світу з усіма рейсами.':'Експортовано сценарій і каталог.');
};
$('open').onclick=()=>{stop();$('file').click()};
$('profile').onclick=()=>{if(editOnly())$('profileFile').click()};
function applyProfile(profile){
 if(!editOnly())return;
 check(profile.format==='economy.model'&&profile.version===1,'Оберіть файл моделі з лабораторії об’єктів.');
 const c=profile.catalog,h=c.templates.household;
 openDialog('Застосувати модель · '+profile.name,
   '<p>Світ отримає правила виробництва, календар, норми, базові ціни та шаблони для нових об’єктів.</p>'+
   '<p>Людей у родині — '+esc(h.people)+'. Посів — '+esc(h.sown)+'. Період полів — '+esc(c.rules.defaultCalendar?.periodDays??c.rules.cycleDays)+' діб.</p>'+
   '<h3>Зміни для вже створених об’єктів</h3>'+
   '<p><label><input type="checkbox" id="modelFields"> Замінити склад, посів, худобу й умови полів усіх типових родин</label></p>'+
   '<p><label><input type="checkbox" id="modelPolicies"> Замінити ремесло, працівників, резерв і місцеві заявки сіл та маєтків</label></p>'+
   '<p><label><input type="checkbox" id="modelCalendar"> Перевести села з місцевих календарів на спільний</label></p>'+
   '<p class="small">Гроші, запаси, каравани, кількість полів, назви та зв’язки збережуться. Умови лабораторного досліду не переносяться.</p>',
   async()=>{
     const next=await api('model/apply',{setup,profile,families:$('modelFields').checked,
       policies:$('modelPolicies').checked,removeLocalCalendars:$('modelCalendar').checked});
     await execute({setup:next},0,'Застосовано модель «'+profile.name+'». Збережіть світ разом з новими правилами.');
     dirty=true;
   });
}
$('profileFile').onchange=guard(async()=>{
 const file=$('profileFile').files[0];$('profileFile').value='';
 if(file)applyProfile(JSON.parse(await file.text()));
});
$('file').onchange=guard(async()=>{
 const file=$('file').files[0];$('file').value='';if(!file)return;
 const j=JSON.parse(await file.text());
 if(j.format==='economy.model')return applyProfile(j);
 if(!canLeave())return;
 await loadSetup(j.modules?{save:j}:{setup:j.scenario?j:{catalog:setup.catalog,scenario:j}});
 $('preset').value='';
});
$('cycles').onclick=editCycles;
$('defs').onclick=editCatalog;
$('add').onclick=guard(()=>editSite(true));
$('auto').onchange=guard(()=>modify(d=>d.scenario.autoTrade=$('auto').checked));
$('link').onclick=()=>{
 linkFrom=linkFrom===null?'':null;edge=-1;render();tell(linkFrom===null?'Скасовано.':layer==='ownership'?'Спочатку оберіть підлеглий об’єкт, потім власника.':'Оберіть перший, а потім другий об’єкт.');
};
async function removeLink(){
 if(edge<0||!editOnly())return;
 const i=edge;edge=-1;await modify(d=>d.scenario[layer].splice(i,1));
}
$('delink').onclick=guard(removeLink);
$('fit').onclick=fit;
$('minus').onclick=()=>{zoom=Math.max(.1,zoom/1.25);draw()};
$('plus').onclick=()=>{zoom=Math.min(5,zoom*1.25);draw()};
document.addEventListener('click',guard(async e=>{
 const b=e.target.closest('[data-layer],[data-pane],[data-select],[data-act]');
 if(!b||busy)return;
 const k=b.dataset;
 if(k.layer){layer=k.layer;edge=-1;linkFrom=null;render();tell(graphHelp[layer]);return}
 if(k.pane){pane=k.pane;render();return}
 if(k.select){pick(k.select);return}
 if(k.act==='edit')editSite();
 if(k.act==='family')editFamily();
 if(k.act==='road')editEdge(...endpoints(edges()[edge]),edge);
 if(k.act==='deleteEdge')await removeLink();
 if(k.act==='remove'&&editOnly()&&confirm('Видалити об’єкт разом з усіма зв’язками?')){
   const id=selected;
   await modify(d=>{
     const s=d.scenario;s.sites=s.sites.filter(n=>n.id!==id);for(const n of s.sites)if(n.influence)delete n.influence[id];
     for(const key of ['trade','ownership','roads'])s[key]=s[key].filter(e=>!endpoints(e).includes(id));
   });
 }
}));
async function advance(steps){
 if(busy||!state)return;
 await execute(running()?{save}:{setup},steps);
}
$('step').onclick=guard(()=>{stop();return advance(1)});
$('day').onclick=guard(()=>{stop();return advance(24/setup.catalog.rules.stepHours)});
$('cycle').onclick=guard(async()=>{
 stop();
 let left=24*(setup.catalog.rules.defaultCalendar?.periodDays??setup.catalog.rules.cycleDays)/setup.catalog.rules.stepHours;
 while(left>0){const n=Math.min(120,left);await advance(n);left-=n}
});
$('back').onclick=guard(async()=>{
 stop();if(!running()||busy||!confirm('Повернути початкові умови? Поточний перебіг буде втрачено.'))return;
 await execute({setup});
});
$('play').onclick=guard(async()=>{
 if(playing){stop();return}
 playing=true;$('play').textContent='Ⅱ Пауза';
 while(playing){await advance(1);await new Promise(r=>setTimeout(r,800))}
});
async function boot(){
 presets=await api('presets');
 html('preset',option('','Зразки світів')+presets.map((p,i)=>option(i,p.scenario.name,i===0)).join(''));
 if(location.hash==='#from-study'){
   const source=sessionStorage.getItem('study-world');
   if(source){$('preset').value='';return loadSetup({setup:JSON.parse(source)})}
 }
 await loadSetup({setup:presets[0]});
}
$('study').onclick=guard(()=>{
 stop();
 if(!setup)return;
 sessionStorage.setItem('graph-setup',JSON.stringify({setup,site:selected}));
 if(!window.open('/objects.html#from-graph','_blank'))tell('Дозвольте відкриття нової вкладки для досліду.',true);
});
guard(boot)();
