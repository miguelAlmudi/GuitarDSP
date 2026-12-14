"""Rebuild TonePack Vol.1: pinned, hash-verified downloads and original experimental DSP data.
Python 3.10+, standard library only. Run from any directory. No captured user audio is used.
Experimental NAM weights are hand-designed LSTM coefficients, NOT trained amp captures.
"""
import argparse
import concurrent.futures
import hashlib
import json
import math
from pathlib import Path
import urllib.parse
import urllib.request
import wave

ROOT = Path(__file__).resolve().parents[1]
PACK = ROOT / 'assets' / 'factory'
RATE = 48000


def download(url):
    request = urllib.request.Request(url, headers={'User-Agent': 'GuitarDSP-TonePack/1.0'})
    with urllib.request.urlopen(request, timeout=60) as response:
        return response.read()


def sha(data):
    return hashlib.sha256(data).hexdigest()


def git_sha(data):
    return hashlib.sha1(f'blob {len(data)}\0'.encode() + data).hexdigest()


def source_asset(spec):
    path = urllib.parse.quote(spec['path'], safe='/')
    url = f"https://raw.githubusercontent.com/{spec['repository']}/{spec['revision']}/{path}"
    target = PACK / spec['file']
    data = target.read_bytes() if target.exists() else b''
    if git_sha(data) != spec['gitBlobSha']:
        data = download(url)
    if git_sha(data) != spec['gitBlobSha']:
        raise ValueError('Upstream Git blob mismatch: ' + spec['path'])
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_bytes(data)
    rate = None
    if spec['kind'] == 'model':
        model = json.loads(data)
        rate = model.get('sample_rate')
    else:
        with wave.open(str(target), 'rb') as wav:
            rate = wav.getframerate()
            if wav.getnchannels() not in (1, 2) or wav.getnframes() > rate:
                raise ValueError('Unsupported IR limits: ' + spec['file'])
    return dict(kind=spec['kind'], file=spec['file'], name=spec['name'], author=spec['author'],
                license=spec['license'], originType=spec['originType'],
                sourceUrl=f"https://github.com/{spec['repository']}/blob/{spec['revision']}/{path}",
                downloadUrl=url, sha256=sha(data), testedSampleRate=RATE, trainingSampleRate=rate,
                notes=spec['notes'] + (' Taxa de treino não declarada; executar a 48 kHz.' if rate is None else ''))


def logit(value):
    return math.log(value / (1 - value))


def experimental_amp(name, gain, lowpass, highpass, head, asymmetry, tone):
    # Each cell implements c[n] = f*c[n-1] + (1-f)*tanh(gain*x+b), h=o*tanh(c).
    # Four parallel cells combine broadband, lowpass, bass subtraction and asymmetry.
    forget = [.03, math.exp(-2*math.pi*lowpass/RATE), math.exp(-2*math.pi*highpass/RATE), .03]
    offsets = [0, 0, 0, asymmetry]
    out_gate = .995
    matrix = []
    for gate in range(4):
        for cell in range(4):
            matrix.extend([gain if gate == 2 else 0, 0, 0, 0, 0])
    bias = [logit(1-f) for f in forget] + [logit(f) for f in forget] + offsets + [logit(out_gate)]*4
    cell_initial = [math.tanh(b) for b in offsets]
    hidden_initial = [out_gate * math.tanh(c) for c in cell_initial]
    head_bias = -sum(w*h for w, h in zip(head, hidden_initial))
    weights = matrix + bias + hidden_initial + cell_initial + head + [head_bias]
    assert len(weights) == 109
    model = dict(version='0.5.4', architecture='LSTM', sample_rate=RATE,
                 config=dict(input_size=1, hidden_size=4, num_layers=1), weights=weights,
                 metadata=dict(name=name, modeled_by='GuitarDSP', gear_type='amp',
                               gear_make='GuitarDSP Experimental', gear_model=name,
                               tone_type=tone, experimental=True,
                               provenance='Hand-designed LSTM4, not trained or measured from physical gear. No brand equivalence.'))
    file = f'Models/{name}.nam'
    data = (json.dumps(model, indent=2, ensure_ascii=False) + '\n').encode()
    (PACK / file).write_bytes(data)
    return dict(kind='model', file=file, name=name, author='GuitarDSP', license='MIT', originType='experimental',
                sourceUrl='tools/Create-TonePack.py', downloadUrl='', sha256=sha(data),
                testedSampleRate=RATE, trainingSampleRate=RATE,
                notes='EXPERIMENTAL: LSTM4 com pesos matemáticos próprios, sem treino/captura de amplificador. Não reproduz marca real. Leve; começar Gain 0 dB e Master -18 dB.')


def biquad(samples, kind, frequency, q=.7071, db=0):
    omega = 2*math.pi*frequency/RATE
    co, si = math.cos(omega), math.sin(omega)
    alpha = si/(2*q)
    if kind == 'peak':
        a = 10**(db/40)
        b0, b1, b2, a0, a1, a2 = 1+alpha*a, -2*co, 1-alpha*a, 1+alpha/a, -2*co, 1-alpha/a
    else:
        b0 = (1+co)/2 if kind == 'highpass' else (1-co)/2
        b1 = -(1+co) if kind == 'highpass' else 1-co
        b2, a0, a1, a2 = b0, 1+alpha, -2*co, 1-alpha
    b0, b1, b2, a1, a2 = [v/a0 for v in (b0,b1,b2,a1,a2)]
    result, z1, z2 = [], 0., 0.
    for x in samples:
        y = b0*x+z1
        z1, z2 = b1*x-a1*y+z2, b2*x-a2*y
        result.append(y)
    return result


def experimental_ir(name, hp, lp, center, mid_db, reflection, stereo=False):
    samples = [1.] + [0.]*4799
    samples = biquad(samples, 'highpass', hp)
    samples = biquad(samples, 'lowpass', lp)
    samples = biquad(samples, 'peak', center, .8, mid_db)
    channels = []
    for ch in range(2 if stereo else 1):
        delay = round(RATE*(reflection+ch*.00023))
        data = [v + (.18*samples[n-delay] if n >= delay else 0) for n,v in enumerate(samples)]
        for n in range(4320,4800):
            data[n] *= .5*(1+math.cos(math.pi*(n-4320)/479))
        channels.append(data)
    # Bound convolution gain by the L1 norm, rather than arbitrarily normalizing sample peaks.
    scale = 1 / max(sum(abs(v) for v in channel) for channel in channels)
    pcm = bytearray()
    for n in range(4800):
        for channel in channels:
            integer = round(max(-.999999, min(.999999, channel[n]*scale))*8388607)
            pcm.extend((integer & 0xffffff).to_bytes(3, 'little'))
    file = f'IRs/{name}.wav'
    with wave.open(str(PACK / file), 'wb') as wav:
        wav.setnchannels(len(channels)); wav.setsampwidth(3); wav.setframerate(RATE); wav.writeframes(pcm)
    return dict(kind='ir', file=file, name=name, author='GuitarDSP', license='MIT', originType='experimental',
                sourceUrl='tools/Create-TonePack.py', downloadUrl='', sha256=sha((PACK / file).read_bytes()),
                testedSampleRate=RATE, trainingSampleRate=RATE,
                notes=f'EXPERIMENTAL: FIR sintético de 100 ms, HP {hp} Hz, LP {lp} Hz, médio {center} Hz/{mid_db:+} dB e reflexão curta. Não é gravação de caixa real.')


def main():
    global PACK
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--pack-root', type=Path, help='Pasta de um pack existente (manifest.json, Models/, IRs/). Padrão: assets/factory do projeto.')
    args = parser.parse_args()
    if args.pack_root is not None:
        PACK = args.pack_root.resolve()
    sources = json.loads((ROOT / 'tools/tone-pack-sources.json').read_text(encoding='utf-8'))
    old = json.loads((PACK / 'manifest.json').read_text(encoding='utf-8'))
    # Keep Vol.1's 25-preset installation ID stable. Apply the separate v2 recipe afterwards.
    expansion = ROOT / 'tools' / 'factory-expansion-v2.json'
    if expansion.exists():
        extras = {a['file'] for a in json.loads(expansion.read_text(encoding='utf-8'))['assets']}
        old = [a for a in old if a['file'] not in extras]
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
        added = list(pool.map(source_asset, sources))
    for args in [
        ('EXP American Clean',1.8,6200,65,[.1,.85,-.08,.05],.04,'clean'),
        ('EXP British Crunch',9,4200,120,[.05,.8,-.15,.15],.12,'crunch'),
        ('EXP Brasil Solid Drive',14,5000,90,[.12,.7,-.18,.2],.1,'drive'),
        ('EXP Modern Tight',24,6000,180,[.15,.75,-.35,.1],.06,'highgain'),
        ('EXP Desert Fuzz',40,3000,80,[0,.65,-.05,.25],.35,'fuzz')]:
        added.append(experimental_amp(*args))
    for args in [
        ('EXP 1x12 Open Bright',90,6500,2400,2,.0004),
        ('EXP 2x12 Alnico Warm',75,4800,1700,3,.0006),
        ('EXP 4x12 Vintage Mid',85,4200,700,3,.0008),
        ('EXP 4x12 Modern Tight',100,6200,350,-3,.0005),
        ('EXP 4x12 Dark Doom',70,3500,350,4,.0011),
        ('EXP 1x10 Small Bright',140,6800,2800,3,.0003),
        ('EXP 2x12 Stereo Wide',80,5500,1100,2,.0007,True)]:
        added.append(experimental_ir(*args))
    by_file = {entry['file']: entry for entry in old}
    by_file.update({entry['file']: entry for entry in added})
    result = list(by_file.values())
    for entry in result:
        entry.setdefault('originType', 'cabinet-ir' if entry['kind']=='ir' else 'community')
    (PACK / 'manifest.json').write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
    ir_names = ['Jester Emerald 4x12 - Patch 1','Jester Brutal 4x12 - Patch 2','Jester Brutal 4x12 - Blend 6',
                'EXP 1x12 Open Bright','EXP 2x12 Alnico Warm','EXP 4x12 Vintage Mid','EXP 4x12 Modern Tight',
                'EXP 4x12 Dark Doom','EXP 2x12 Stereo Wide']
    def reference(entry):
        return entry['sha256'] + '-' + Path(entry['file']).name
    presets = []
    for index, amp in enumerate(e for e in result if e['kind']=='model'):
        ir_name = ir_names[index % len(ir_names)]
        if amp['originType']=='experimental':
            ir_name = {'EXP American Clean':'EXP 1x12 Open Bright','EXP British Crunch':'EXP 4x12 Vintage Mid',
                       'EXP Brasil Solid Drive':'EXP 2x12 Alnico Warm','EXP Modern Tight':'EXP 4x12 Modern Tight',
                       'EXP Desert Fuzz':'EXP 4x12 Dark Doom'}[amp['name']]
        ir = next(e for e in result if e['kind']=='ir' and e['name']==ir_name)
        digital = amp['originType']=='digital-modeler'
        presets.append(dict(Name=f'PACK {index+1:02d} | '+amp['name'],
            Tone=dict(Model=reference(amp),Ir=reference(ir),GainDb=0,MasterDb=-24,
                      AmpBypass=False,CabBypass=digital,Muted=False,
                      Gate=dict(Enabled=False,ThresholdDb=-55,ReleaseMs=200))))
    (PACK / 'presets.json').write_text(json.dumps(dict(Id='guitardsp-tonepack-vol1-20261212',Presets=presets),indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
    for path, target in [('trunk/IR/BestPlugins_Amps/LICENSE','BestPlugins-origin.txt'), ('trunk/COPYING','BestPlugins-GPL-2.0.txt')]:
        url = 'https://raw.githubusercontent.com/brummer10/guitarix/c18479644306d148985196336f1c291bcfaac632/'+path
        (PACK / 'licenses' / target).write_bytes(download(url))
    (PACK / 'licenses' / 'GuitarDSP-experimental-MIT.txt').write_bytes((ROOT/'LICENSE').read_bytes())
    print(f'Pack ready: {sum(a["kind"]=="model" for a in result)} NAMs, {sum(a["kind"]=="ir" for a in result)} IRs')
    for entry in added:
        print(f'{entry["kind"]}: {entry["name"]}; {entry["originType"]}; rate {entry["trainingSampleRate"]}')


if __name__ == '__main__':
    main()
