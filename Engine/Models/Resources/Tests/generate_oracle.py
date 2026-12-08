"""Independent numerical oracle from legacy formulas; generates C# test input/output fixtures.
This is not an execution of the NG C# implementation.
"""
import json, math, random, pathlib
ROOT=pathlib.Path(__file__).resolve().parents[1]

def read(p): return json.loads((ROOT/p).read_text())
def h(a,b): return 2*a*b/(a+b) if a+b>1e-12 else 0.
def directional(p,dx,dy):
    a=1 if dx==0 else p['east' if dx>0 else 'west'];b=1 if dy==0 else p['south' if dy>0 else 'north']
    return math.sqrt(a*b) if dx and dy else a*b

def reference(old, profiles, ph, w, hh, dt):
    available=[]; local=[]; saturation=[]; weights=[0.]*len(old); edges=[]
    for r,p in zip(old,profiles):
        loss=min(r,(r*(1-math.exp(-p['decay']*dt)) if ph['spoilage'] else 0)+(p['flat']*dt if ph['absorption'] else 0))
        available.append(r-loss);saturation.append(r/p['capacity'])
        local.append(p['generation']*dt*(max(0,1-r/p['capacity']) if ph['generationModel']=='Saturating' else 1) if ph['generate'] else 0)
    if ph['diffusion']:
        for i,a in enumerate(profiles):
            x,y=i%w,i//w
            for dx,dy in [(1,0),(0,1)]+([(1,1),(-1,1)] if ph['diagonals'] else []):
                xx,yy=x+dx,y+dy
                if not(0<=xx<w and 0<=yy<hh):continue
                j=yy*w+xx;b=profiles[j]
                if min(a['permeability'],b['permeability'])<=0:continue
                if dx and dy and ph['preventCornerCut'] and min(profiles[i+dx]['permeability'],profiles[i+w]['permeability'])<=0:continue
                diff=saturation[i]-saturation[j]
                if abs(diff)<=1e-12:continue
                donor,receiver,sign=(i,j,1) if diff>0 else (j,i,-1)
                if ph['retention'] and available[donor]<=profiles[donor]['minimum']:continue
                ci,cj=profiles[donor]['capacity'],profiles[receiver]['capacity'];hm=h(ci,cj)
                coeff=ph['mobility']*h(a['permeability'],b['permeability'])/(2 if dx and dy else 1)
                if ph['directional']:coeff*=h(directional(a,sign*dx,sign*dy),directional(b,sign*dx,sign*dy))
                model=ph['model'];cap={'A':100.,'B':hm,'C':ci,'Blend':hm**(1-ph['beta'])*ci**ph['beta'],'Custom':hm}[model]
                g=coeff*cap*abs(diff)**(ph['alpha']-1)
                weights[i]+=g;weights[j]+=g;edges.append((i,j,g*diff*dt))
    scale=[min(1,.5*p['capacity']/(dt*weight)) if weight>1e-12 else 1 for p,weight in zip(profiles,weights)]
    edges=[(i,j,q*min(scale[i],scale[j])) for i,j,q in edges];out=[0.]*len(old)
    for i,j,q in edges:out[i if q>0 else j]+=abs(q)
    budget=[min(1,max(0,av-(p['minimum'] if ph['retention'] else 0))/q) if q>1e-12 else 1 for av,p,q in zip(available,profiles,out)]
    change=[0.]*len(old)
    for i,j,q in edges:
        q*=budget[i if q>0 else j];change[i]-=q;change[j]+=q
    result=[max(0,a+b+c) for a,b,c in zip(available,local,change)]
    assert all(math.isfinite(v) and v>=0 for v in result)
    assert math.isclose(math.fsum(result),math.fsum(available)+math.fsum(local),rel_tol=1e-10,abs_tol=1e-9)
    return result

def generate():
    rng=random.Random(1327); vectors=[]
    catalog=read('Data/Definitions/TerrainTypes.json'); rs=read('Data/Definitions/ResourceTypes.json')
    for preset in ['Legacy','EntityLab07']:
        t=read('Data/Presets/Terrain/'+preset+'.json');p=read('Data/Presets/Physics/'+preset+'.json');terrains=[x for x in catalog if x['id'] in t['terrainIds']]
        for model in ['A','B','C','Blend','Custom']:
            for run in range(12):
                w,hh=4,3; types=[rng.choice(t['terrainIds']) for _ in range(w*hh)];dt=rng.choice([.25,1,3,6]);rid=rng.choice(t['resourceIds']);profile=t['profiles'][rid];stock=[rng.uniform(0,2*profile[x]['capacity']) for x in types]
                ph={**p['layers'][rid],'model':model,'alpha':rng.choice([.6,1.,1.8,2.5]),'beta':rng.random(),'diagonals':bool(run%2),'formula':'k * h * pow(ds, alpha)','retention':preset=='EntityLab07'}
                expected=reference(stock,[profile[x] for x in types],ph,w,hh,dt)
                world=dict(width=w,height=hh,cellMeters=250,startHour=0,stepHours=dt,terrainIds=types,terrains=terrains,resources=[x for x in rs if x['id']==rid],layers=[dict(resourceId=rid,physics=ph,terrainProfiles=profile)],initialStocks={rid:stock})
                vectors.append(dict(name=f'{preset}-{model}-{run}',world=world,expected={rid:expected}))
    output=ROOT/'Tests/Fixtures/oracle_vectors.json';output.write_text(json.dumps(vectors,ensure_ascii=False,separators=(',',':'))+'\n');print(f'PASS: {len(vectors)} independent numerical oracle vectors, {sum(len(next(iter(v["expected"].values()))) for v in vectors)} cell outputs, all finite and mass-conservative. C# comparisons remain to run.')
if __name__=='__main__':generate()
