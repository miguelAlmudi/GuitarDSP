# Timbres inspirados em bandas — GuitarDSP 0.15

Os **16 presets BAND 01–16** aparecem automaticamente ao abrir a versão 0.15. São receitas próprias de partida usando os NAMs/IRs já incluídos: não são presets oficiais, capturas dos artistas ou reprodução garantida de um disco. A biblioteca passa a **51 presets**, mantendo 35 modelos e 34 IRs.

| Preset | Tipo | Base disponível | Efeitos principais |
|---|---|---|---|
| BAND 01 · Metallica – Clean | Limpo | Fender Twin clean | Compressor leve, chorus e room |
| BAND 02 · Metallica – Distorção Ritmo | Distorção | Mesa Mark IV, origem LT não detalhada | Gate, EQ de médios recuados |
| BAND 03 · Metallica – Solo Wah | Distorção | Mesmo Mark IV | Delay, room e wah armado por tecla |
| BAND 04 · Pantera – Clean | Limpo | Fender Twin Vibrato | Compressor, chorus mais evidente e room |
| BAND 05 · Pantera – Distorção Ritmo | Distorção | Peavey 5150 | Gate e médios escavados |
| BAND 06 · Pantera – Solo | Distorção | Peavey 5150 | Médios mais presentes, delay curto e room |
| BAND 07 · Green Day – Crunch | Overdrive / Crunch | Marshall JCM2000 crunch | Médios fortes, room discreto |
| BAND 08 · Green Day – Distorção | Distorção | Marshall JVM OD2 | Mais saturação, ritmo seco |
| BAND 09 · Offspring – Crunch | Overdrive / Crunch | Marshall JCM2000 crunch | Ataque aberto e seco |
| BAND 10 · Offspring – Distorção | Distorção | Marshall JVM OD2 | Ritmo firme, room muito discreto |
| BAND 11 · Nirvana – Clean Chorus | Limpo | Fender Twin clean | Chorus mais profundo |
| BAND 12 · Nirvana – Distorção | Distorção | Marshall JVM OD2 | Médios presentes e menos brilho |
| BAND 13 · AC DC – Crunch | Overdrive / Crunch | Marshall JCM2000 crunch | Ganho menor e pouca ambiência |
| BAND 14 · Alice in Chains – Clean | Limpo | Friedman Dirty Shirley clean | Chorus discreto e room |
| BAND 15 · Alice in Chains – Distorção | Distorção | Friedman Dirty Shirley crunch | Ganho maior, corpo e médios |
| BAND 16 · Linkin Park – Distorção | Distorção | ENGL Savage via Axe-Fx II | Gate e ritmo moderno seco |

Os IRs são variações Jester já licenciadas no pacote. Não há novas capturas nem downloads de timbres de artistas. Todos começam com afinação digital e pitches criativos desligados. O wah do BAND 03 só se move quando você aciona sua tecla local de wah.

## Ajustar com sua guitarra

Os níveis foram aproximados com uma frase sintética de cordas graves. Isso não garante volumes percebidos iguais com qualquer guitarra. Comece ajustando **Gain/Input** à sua entrada. Se o clean saturar, abaixe Gain; compense depois com Volume/Master. Gain altera a entrada do modelo; os níveis posteriores ajustam o volume. Chorus/delay/reverb podem ser refinados no painel.

Não há troca automática de afinação conforme a banda. Afine a guitarra conforme a música, ou selecione manualmente uma transposição digital compatível quando precisar. Nenhuma microafinação específica de gravação foi aplicada.

A instalação acrescenta somente esta coleção, uma vez. Presets pessoais com o mesmo nome são preservados, os 35 presets anteriores não são regravados e apagar um BAND não o faz reaparecer a cada abertura. Seus ajustes atuais, dispositivos e filtros também são preservados.

## Referências para a direção dos timbres

- **Metallica clean:** a [Roland associa Hetfield ao JC-120 e aos cleans de One/Sanitarium](https://articles.roland.com/roland-jc-120-the-clean-sound-revolution/). O pacote usa um Twin com chorus como alternativa disponível; não contém um modelo JC-120. O Mark IV disponível também não é um Mark IIC+ nem captura do rig da banda.
- **Pantera:** [Dimebag descreveu o uso de Randall em entrevista](https://www.guitarworld.com/features/dimebag-darrell-far-beyond-driven). Aqui, o 5150 é uma alternativa para a intenção de ritmo agressivo; não se afirma equivalência ao Randall.
- **Green Day:** a [Marshall documenta a origem do Dookie Mod](https://www.marshall.com/gb/en/backstage/milestone-moments/the-dookie-mod). As receitas usam JCM2000/JVM do pacote, sem alegar o circuito modificado ou o amplificador oficial.
- **Offspring:** [Holland e Noodles relataram combinar diferentes amplificadores](https://www.guitarworld.com/features/the-offspring-we-wanted-to-go-back-to-basics-heavy-guitars-bass-and-drums-and-a-melodic-song-underneath-all-that). Os dois presets são interpretações simples com um único modelo, não uma reconstrução dessas combinações.

Os extras seguem direções gerais de clean, grunge, crunch e ritmo pesado. Os nomes das bandas identificam a inspiração; não indicam vínculo ou endosso. As notas de cada receita aparecem no tooltip do preset e no JSON.

## Reprodução e validação

`node tools/Create-BandPresets.mjs` recria `assets/factory/presets-bands.json`. Antes de referenciar um arquivo, o gerador confere seu SHA-256 contra o manifesto. Ajustes próprios sob a licença MIT do projeto; licenças dos NAM/IRs permanecem as dos respectivos autores.

`dotnet run --project tests/GuitarDsp.Tests -c Release -- --presets-only` cobre filtros, metadados, instalação e processamento dos 16 timbres. Níveis em `validation/v0.15-band-levels.csv`; metodologia e limites em [VALIDATION.md](VALIDATION.md). Não houve audição com guitarra real ou comparação de áudio com gravações das bandas.
