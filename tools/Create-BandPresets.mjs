// Original MIT starter settings, not artist captures or proprietary presets.
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import {fileURLToPath} from 'node:url';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..');
const factory=path.join(root,'assets','factory');
const assets=JSON.parse(fs.readFileSync(path.join(factory,'manifest.json'),'utf8'));
function ref(name,kind){
  const asset=assets.find(a=>a.kind===kind && path.basename(a.file)===name);
  if(!asset)throw Error('Missing factory asset '+name);
  if(crypto.createHash('sha256').update(fs.readFileSync(path.join(factory,asset.file))).digest('hex')!==asset.sha256)throw Error('Asset hash mismatch '+name);
  return asset.sha256+'-'+path.basename(asset.file);
}
const amps={twin:'Fender Twin clean - Tim R.nam',vibrato:'Fender Twin vibrato clean - Tim R.nam',
  mesa:'Mesa Mark IV origem LT - Roman A.nam',peavey:'5150 high gain - Helga B.nam',marshall:'Marshall JCM900 crunch - Tim R.nam',
  jvm:'Marshall JVM OD2 red - Phillipe P.nam',jcm:'Marshall JCM2000 crunch - Tim R.nam',
  friedmanClean:'Friedman Dirty Shirley clean - Sascha S.nam',friedman:'Friedman Dirty Shirley crunch - Sascha S.nam',
  engl:'ENGL Savage via Axe-Fx II - Tom C.nam'};
const cabs={clean:'Jester Emerald 4x12 - Patch 1.wav',warm:'Jester Emerald 4x12 - Patch 3.wav',
  rhythm:'Jester Brutal 4x12 - Blend 6.wav',vintage:'Jester Brutal 4x12 - Patch 1.wav',dark:'Jester Brutal - dark bright blend.wav'};
const eq=(BassDb=0,MidDb=0,TrebleDb=0,PresenceDb=0,DepthDb=0,VolumeDb=0)=>({EqEnabled:true,BassDb,MidDb,TrebleDb,PresenceDb,DepthDb,VolumeDb,Bright:0,Sag:0});
const fx=(chorus=false,delay=false,reverb=false,extra={})=>({ChorusEnabled:chorus,ChorusRateHz:.7,ChorusDepthMs:4,ChorusMix:.22,
  DelayEnabled:delay,DelayTimeMs:360,DelayFeedback:.26,DelayMix:.18,ReverbEnabled:reverb,ReverbDecaySeconds:1.8,ReverbMix:.12,...extra});
const collection={Id:'guitardsp-band-starters-v0.15-20261218',Presets:[]};
function add(name,usage,amp,cab,gain,ampSettings,effects,notes,extra={}){
  const clean=usage==='Clean',lead=name.includes('Solo');
  collection.Presets.push({Name:`BAND ${String(collection.Presets.length+1).padStart(2,'0')} | ${name}`,Usage:usage,
    Notes:'INSPIRADO / experimental: ajuste inicial próprio, não é preset oficial nem captura do artista. '+notes+' Ajuste Gain à sua entrada e Master ao volume de uso. Afinação digital desligada.',
    Tone:{Model:ref(amps[amp],'model'),Ir:ref(cabs[cab],'ir'),GainDb:gain,MasterDb:-24,AmpBypass:false,CabBypass:false,Muted:false,
      Amp:ampSettings,Effects:effects,Gate:{Enabled:!clean,ThresholdDb:lead?-64:-60,ReleaseMs:lead?280:160},
      Pedals:{Compressor:{Enabled:clean,ThresholdDb:-25,Ratio:2,MakeupDb:0},Tuning:{Enabled:false,SourceId:'standard',TargetId:'d-standard'}},...extra}});
}
add('Metallica - Clean','Clean','twin','clean',18,eq(0,-1,2,1,0,12),fx(true,false,true),
  'Clean brilhante com chorus discreto para arpejos. O pacote usa Twin como substituto; não inclui JC-120.');
add('Metallica - Distorcao Ritmo','Distortion','mesa','rhythm',8,eq(1.5,-3,2,1.5,1),fx(),
  'Palm mutes secos, médios recuados e ataque firme. Modelo disponível é Mark IV de origem LT não detalhada, não Mark IIC+ nem captura de Hetfield.');
add('Metallica - Solo Wah','Distortion','mesa','rhythm',10,eq(.5,1.5,1.5,1,0),fx(false,true,true,{DelayTimeMs:380,DelayMix:.20,ReverbMix:.14}),
  'Solo com médios presentes e delay. Wah armado: use sua tecla local de wah; ele não fica varrendo sozinho.',
  {Pedals:{Wah:{Enabled:true,HeelHz:300,ToeHz:2300,Resonance:3.5,RiseMs:180,FallMs:250,Mix:1},Tuning:{Enabled:false}}});
add('Pantera - Clean','Clean','vibrato','warm',18,eq(1,-1.5,1.5,.5,0,12),fx(true,false,true,{ChorusRateHz:.55,ChorusDepthMs:6,ChorusMix:.30,ReverbMix:.15}),
  'Arpejos limpos modulados e ambiente curto. Twin é uma base disponível, não reprodução do equipamento de Dimebag.');
add('Pantera - Distorcao Ritmo','Distortion','peavey','rhythm',6,eq(2,-5,2,2,1),fx(),
  'Ataque agressivo e médios escavados para groove. Usa Peavey 5150 como alternativa: o pacote não contém Randall.');
add('Pantera - Solo','Distortion','peavey','dark',8,eq(1,-1,1.5,1,0),fx(false,true,true,{DelayTimeMs:310,DelayMix:.17,ReverbDecaySeconds:1.6,ReverbMix:.10}),
  'Mais médios que o ritmo para sustain e articulação, com eco curto. Não aplica a microafinação das gravações da banda.');
add('Green Day - Crunch','Overdrive','jcm','vintage',2,eq(-1,3,1,.5),fx(false,false,true,{ReverbDecaySeconds:1,ReverbMix:.06}),
  'Crunch britânico de médios fortes para power chords. JCM2000 é alternativa do pacote, não Marshall com Dookie Mod.');
add('Green Day - Distorcao','Distortion','jvm','rhythm',3,eq(-.5,2.5,1.5,1),fx(),
  'Variação de maior saturação para punk rock. Evita excesso de graves para não embolar palhetadas.');
add('Offspring - Crunch','Overdrive','jcm','vintage',3,eq(-.5,1.5,1.5,1),fx(),
  'Crunch aberto para acordes e oitavas. Construção editorial usando Marshall do pacote, sem preset oficial da banda.');
add('Offspring - Distorcao','Distortion','jvm','rhythm',5,eq(.5,1,1.5,1),fx(false,false,true,{ReverbDecaySeconds:1,ReverbMix:.05}),
  'Ritmo de punk melódico, ataque definido e médios presentes. JVM é alternativa disponível.');
add('Nirvana - Clean Chorus','Clean','twin','warm',18,eq(.5,0,-.5,0,0,12),fx(true,false,false,{ChorusRateHz:.5,ChorusDepthMs:7,ChorusMix:.33}),
  'Clean com modulação mais evidente para arpejos. Chorus próprio do app; não é emulação Small Clone.');
add('Nirvana - Distorcao','Distortion','jvm','vintage',7,eq(1,2,-1,-.5),fx(),
  'Distorção com médios e menos brilho extremo para grunge. Não simula um DS-1 ou equipamento original da banda.');
add('AC DC - Crunch','Overdrive','jcm','vintage',-2,eq(-1,2,1,.5),fx(false,false,true,{ReverbDecaySeconds:.9,ReverbMix:.06}),
  'Crunch mais aberto, pouca ambiência e dinâmica de palhetada. Ajuste o volume da guitarra para limpar.');
add('Alice in Chains - Clean','Clean','friedmanClean','warm',12,eq(1,.5,-1,0,0,6),fx(true,false,true,{ChorusRateHz:.4,ChorusMix:.14,ReverbDecaySeconds:2,ReverbMix:.13}),
  'Clean encorpado e escuro com ambiência. Friedman é uma base disponível, sem alegação de capturar o rig do artista.');
add('Alice in Chains - Distorcao','Distortion','friedman','dark',12,eq(1.5,2,-1,.5,1),fx(false,false,true,{ReverbMix:.07}),
  'Ritmo encorpado com médios fortes. Ajustes próprios inspirados em rock pesado, sem correspondência a um álbum específico.');
add('Linkin Park - Distorcao','Distortion','engl','rhythm',8,eq(1.5,-1.5,1,1.5,.5),fx(),
  'Ritmo moderno seco e fechado. ENGL via Axe-Fx II é alternativa do pacote, não captura Diezel ou da banda.');
// Starting post-amp levels, calibrated only against the synthetic phrase in tests.
const masters=[-18,-36,-33,-18,-22.5,-20.5,-24,-24,-24,-24,-20,-24,-20,-29,-34,-18];
collection.Presets.forEach((preset,index)=>preset.Tone.MasterDb=masters[index]);
fs.writeFileSync(path.join(factory,'presets-bands.json'),JSON.stringify(collection,null,2)+'\n');
console.log(`Wrote ${collection.Presets.length} original band starter presets; 35 NAMs and 34 IRs unchanged.`);
