"""Data import and dependency checks; this is not a C# compiler or runtime test."""
import json, math, pathlib, re, xml.etree.ElementTree as ET
R=pathlib.Path(__file__).resolve().parents[1]
def read(p):return json.loads((R/p).read_text())
def check():
    ts=read('Data/Definitions/TerrainTypes.json');rs=read('Data/Definitions/ResourceTypes.json');tids={t['id'] for t in ts};rids={r['id'] for r in rs}
    assert len(tids)==len(ts)==11 and "woodland" in tids and len(rids)==len(rs)==9
    assert len({t['color'].upper() for t in ts})==len(ts)
    assert all(re.fullmatch(r'#[0-9a-fA-F]{6}',t['color']) for t in ts+rs)
    old=read('Tests/Fixtures/LegacyTerrain.json');el=read('Tests/Fixtures/EntityLabTerrain.json');ef=read('Tests/Fixtures/EntityLabFields.json');old_p=read('Data/Presets/Terrain/Legacy.json');new_p=read('Data/Presets/Terrain/EntityLab07.json');n=0
    aliases={'food':'Зерно','wood':'Деревина','iron':'Залізо','water':'Вода','boards':'Дошки','goods':'Вироби'}
    for t in old['terrain_types']:
        assert next(x for x in ts if x['id']==t['id'])['color']==t['color']
        for r,original in aliases.items():
            src={**t['properties'],**t['resources'][original]};dest=old_p['profiles'][r][t['id']]
            for k,v in src.items():
                if isinstance(v,(float,int)):
                    assert math.isclose(dest['permeability' if k=='p' else k],v,rel_tol=1e-12);n+=1
    print(f'PASS Legacy: {n} original numerical parameters, 8 PNG colors preserved')
    n=0
    for t,v in el.items():
        for r,original in [('food','Food'),('water','Water'),('wood','Wood'),('goods','Goods')]:
            dest=new_p['profiles'][r][{'Marsh':'swamp','Town':'settlement'}.get(t,t.lower())]
            for k,x in v['resources'][original].items():
                factor=6 if k in ('generation','flat','decay') else 1
                assert math.isclose(dest['permeability' if k=='p' else k]*factor,x,rel_tol=1e-12,abs_tol=1e-14);n+=1
    print(f'PASS EntityLab07: {n} source profile values after documented hourly conversion')
    ph=read('Data/Presets/Physics/EntityLab07.json')
    for k,v in ef.items():assert math.isclose(ph['layers'][k.lower()]['mobility']*6,v['mobility'],rel_tol=1e-12)
    for file in (R/'Data/Presets/Terrain').glob('*.json'):
        d=json.loads(file.read_text());assert set(d['terrainIds'])<=tids and set(d['resourceIds'])<=rids;assert set(d['profiles'])==set(d['resourceIds'])
        for r,profiles in d['profiles'].items():
            assert set(profiles)==set(d['terrainIds'])
            numeric={'capacity','permeability','generation','flat','decay','east','west','north','south','minimum','initial'}
            for p in profiles.values():
                assert numeric <= p.keys() <= numeric | {'dependencies','generationOverride'}
                assert p['capacity']>0 and all(math.isfinite(p[key]) and p[key]>=0 for key in numeric)
                assert p.get('generationOverride') in (None,'Constant','Saturating')
                deps=p.get('dependencies',[])
                assert len({dep['resourceId'] for dep in deps})==len(deps)
                for dep in deps:
                    assert dep['resourceId'] in d['resourceIds']
                    assert all(math.isfinite(dep[k]) for k in ('minimum','optimal','floor'))
                    assert dep['optimal']>0 and 0<=dep['minimum']<=dep['optimal'] and 0<=dep['floor']<=1
    for file in (R/'Data/Presets/Experiments').glob('*.json'):
        d=json.loads(file.read_text());t=read('Data/Presets/Terrain/'+d['terrainPresetId']+'.json');p=read('Data/Presets/Physics/'+d['physicsPresetId']+'.json');o=read('Data/Presets/Objects/'+d['objectPresetId']+'.json');assert set(t['resourceIds'])==set(p['layers']);assert d['fillTerrainId'] in t['terrainIds']
        for ob in o['types']:assert all(q['resourceId'] in t['resourceIds'] for q in ob['inputs']+ob['outputs']+ob.get('storage',[]))
        for g in p.get('influenceGroups',[]):assert set(g['resourceIds'])<=set(t['resourceIds'])
    print('PASS preset references and complete per-resource terrain profiles')
    for file in R.rglob('*.csproj'):
        x=ET.parse(file).getroot();assert x.tag=='Project'
        for ref in x.findall('.//ProjectReference'):assert (file.parent/ref.attrib['Include']).exists()
    for folder in ['API','Core','Support']:
        for file in (R/folder).rglob('*.cs'):
            assert not re.search(r'^using Godot\b',file.read_text(),re.M)
        assert all('Godot' not in p.read_text() for p in (R/folder).glob('*.csproj'))
    assert len(list((R/'API').glob('*.csproj')))==1 and 'ProjectReference' not in (R/'API/Resources.API.csproj').read_text()
    print('PASS static project references: independent API/Core/Support; no Godot imports')
    print('NOTICE: C# compilation, runtime tests, UI and performance are NOT verified in this environment.')
if __name__=='__main__':check()
