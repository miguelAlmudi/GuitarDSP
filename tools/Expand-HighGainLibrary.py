"""Append pinned high-gain data, preserving every existing asset and preset collection.
Python standard library only; no user audio, executable downloads or model training.
"""
import concurrent.futures
import hashlib
import io
import json
from pathlib import Path
import urllib.parse
import urllib.request
import wave

ROOT = Path(__file__).resolve().parents[1]
PACK = ROOT / 'assets/factory'


def obtain(spec):
    encoded = urllib.parse.quote(spec['path'], safe='/')
    url = f"https://raw.githubusercontent.com/{spec['repository']}/{spec['revision']}/{encoded}"
    path = PACK / spec['file']
    data = path.read_bytes() if path.exists() else b''
    def blob(value):
        return hashlib.sha1(f'blob {len(value)}\0'.encode() + value).hexdigest()
    if blob(data) != spec['sourceGitBlob']:
        request = urllib.request.Request(url, headers={'User-Agent': 'GuitarDSP-library/0.17'})
        with urllib.request.urlopen(request, timeout=45) as response:
            data = response.read()
    if blob(data) != spec['sourceGitBlob']:
        raise ValueError('Source blob mismatch: ' + spec['path'])
    if spec['kind'] == 'ir':
        with wave.open(io.BytesIO(data), 'rb') as wav:
            rate = wav.getframerate()
            if wav.getnchannels() not in (1, 2) or wav.getnframes() > rate:
                raise ValueError('Unsupported IR: ' + spec['path'])
    else:
        rate = json.loads(data).get('sample_rate')
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)
    return dict(kind=spec['kind'], file=spec['file'], name=spec['name'], author=spec['author'],
                license=spec['license'], originType=spec['originType'], suggestedUse=spec['suggestedUse'],
                notes=spec['notes'], usageNotes=spec['usageNotes'],
                sourceUrl=f"https://github.com/{spec['repository']}/blob/{spec['revision']}/{encoded}",
                downloadUrl=url, sha256=hashlib.sha256(data).hexdigest(),
                testedSampleRate=48000, trainingSampleRate=rate)


def main():
    config = json.loads((ROOT / 'tools/high-gain-library-v0.17.json').read_text(encoding='utf-8-sig'))
    manifest_path = PACK / 'manifest.json'
    entries = json.loads(manifest_path.read_text(encoding='utf-8-sig'))
    before = {a['file']: a for a in entries}
    with concurrent.futures.ThreadPoolExecutor(max_workers=3) as pool:
        added = list(pool.map(obtain, config['assets']))
    for entry in added:
        if entry['file'] in before and before[entry['file']]['sha256'] != entry['sha256']:
            raise ValueError('Refusing to replace an existing asset')
        if entry['file'] not in before:
            entries.append(entry)
    if len({a['sha256'] for a in entries}) != len(entries):
        raise ValueError('Duplicate asset bytes')
    presets = []
    masters = {spec['file']: spec.get('presetMasterDb', -24) for spec in config['assets']}
    amps = [a for a in added if a['kind'] == 'model']
    irs = [a for a in added if a['kind'] == 'ir']
    def reference(entry):
        return entry['sha256'] + '-' + Path(entry['file']).name
    for index, amp in enumerate(amps):
        ir = irs[index % len(irs)]
        presets.append(dict(Name=f"HG {index+1:02d} | {amp['name']}", Usage='Distortion',
            Notes='Ponto de partida de alto ganho, não oficial. IR de correspondência espectral; não atesta caixa física. Ajuste Gain e Master para sua guitarra.',
            Tone=dict(Model=reference(amp), Ir=reference(ir), GainDb=0, MasterDb=-24,
                      Amp=dict(VolumeDb=-3))))
        presets[-1]['Tone']['MasterDb'] = masters[amp['file']]
    manifest_path.write_text(json.dumps(entries, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
    (PACK / 'presets-highgain.json').write_text(json.dumps(dict(Id=config['id'], Presets=presets), ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
    print(f'Added {len(amps)} NAMs, {len(irs)} match IRs and {len(presets)} presets; previous collections preserved.')


if __name__ == '__main__':
    main()
