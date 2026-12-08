"""Independent numerical reference for the diffusion step (not a Godot execution).
Run: python tests/reference_check.py. No dependencies.
"""
import math
import random


def diffuse(old, caps, edges, available, k, alpha, beta, dt, model):
    n = len(old)
    sat = [r / c for r, c in zip(old, caps)]
    weight = [0.] * n
    raw = []
    for i, j, fwd, rev in edges:
        d = sat[i] - sat[j]
        q = 0.
        if abs(d) > 1e-12:
            ci = caps[i if d > 0 else j]
            h = 2 * caps[i] * caps[j] / (caps[i] + caps[j])
            c = [100., h, ci, h ** (1-beta) * ci ** beta][model]
            g = k * (fwd if d > 0 else rev) * c * abs(d) ** (alpha-1)
            weight[i] += g
            weight[j] += g
            q = g * d * dt
        raw.append(q)
    scale = [min(1., .5*c/(dt*w)) if w > 1e-12 else 1. for c, w in zip(caps, weight)]
    outgoing = [0.] * n
    for z, (i, j, *_rest) in enumerate(edges):
        raw[z] *= min(scale[i], scale[j])
        outgoing[i if raw[z] > 0 else j] += abs(raw[z])
    budget = [min(1., max(0., r)/q) if q > 1e-12 else 1. for r, q in zip(available, outgoing)]
    change = [0.] * n
    for (i, j, *_rest), q in zip(edges, raw):
        q *= budget[i if q > 0 else j]
        change[i] -= q
        change[j] += q
    return [max(0., a+c) for a, c in zip(available, change)]


def check():
    rng = random.Random(20261129)
    max_error = 0.
    for model in range(4):
        for _ in range(500):
            n = 25
            caps = [10**rng.uniform(0, 5) for _ in range(n)]
            old = [c*rng.uniform(0, 20) for c in caps]
            available = [r*rng.random() for r in old]
            edges = [(i,j,rng.uniform(0,20),rng.uniform(0,20)) for i in range(n) for j in range(i+1,n) if rng.random()<.17]
            out = diffuse(old,caps,edges,available,10**rng.uniform(-3,1),rng.uniform(.5,3),rng.random(),10**rng.uniform(-2,1),model)
            err = abs(math.fsum(out)-math.fsum(available))
            max_error = max(err,max_error)
            assert all(math.isfinite(x) and x >= 0 for x in out)
            assert err < 1e-9*max(1,math.fsum(available))
            # Diffusion alone keeps saturation inside the previous global range.
            out = diffuse(old,caps,edges,old,10,2.5,.7,5,model)
            assert min(old[i]/caps[i] for i in range(n))-1e-9 <= min(out[i]/caps[i] for i in range(n))
            assert max(out[i]/caps[i] for i in range(n)) <= max(old[i]/caps[i] for i in range(n))+1e-9
    # Only adjacent links are traversed each tick, regardless of the coefficient.
    out = diffuse([300.,0.,0.],[100.]*3,[(0,1,1,1),(1,2,1,1)],[300.,0.,0.],100,1,.7,10,3)
    assert out[1]>0 and out[2]==0 and abs(sum(out)-300)<1e-9
    # Zero direction multiplier blocks flow; reverse flow is allowed.
    assert diffuse([100.,0.],[100.]*2,[(0,1,0,1)],[100.,0.],1,1,.7,1,3)==[100.,0.]
    assert diffuse([0.,100.],[100.]*2,[(0,1,0,1)],[0.,100.],1,1,.7,1,3)[0]>0
    print(f'PASS: 2000 random configurations (4 models), positivity, conservation, saturation range; locality and directional flow.')
    print(f'Max absolute balance error: {max_error:.9g}')

if __name__ == '__main__':
    check()
