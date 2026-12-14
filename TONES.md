# Biblioteca de timbres — GuitarDSP 0.11 / TonePack Vol.2

**35 modelos NAM + 34 IRs WAV + 35 presets de partida**, já incluídos no aplicativo. São 10 NAMs e 10 IRs a mais que a versão 0.10.1. O pack completo separado contém os mesmos dados; não é preciso importá-lo novamente se usar o aplicativo atualizado.

## Etiquetas nos três menus

Os nomes são exibidos como `[Clean] Nome`, `[Overdrive / Crunch] Nome`, `[Distorção] Nome` ou `[Fuzz] Nome`. Há combinações, como Clean/Overdrive, e Versátil para indicações amplas. São sugestões editoriais baseadas na identificação/ajustes da captura e no uso proposto para o pack; não resultam de audição comparativa profissional. O nível de entrada, Gain e guitarra podem mudar a saturação. A taxa de treino desconhecida e a procedência de modelador digital continuam indicadas no tooltip.

No **IR**, `[Sug.: Clean / Overdrive]` ou `[Sug.: Overdrive / Distorção]` indica uma combinação inicial. IR é filtro linear: não cria clean, overdrive ou distorção por si só e pode ser usado com outros estilos. Os presets recebem a indicação do AMP salvo, independentemente da caixa escolhida. AMP em bypass e imports sem metadados verificados ficam sem classificação; o app não tenta deduzir o ganho só pelo nome de um arquivo. Um alias de conteúdo conhecido só herda a indicação depois de conferir seus bytes.

As etiquetas são apresentação: não alteram nomes/arquivos, pesos NAM, IRs ou o JSON dos seus timbres. A busca por teclado continua usando o nome original. Passe o mouse sobre o menu/item para ler a indicação completa e os créditos, mesmo se o nome não couber na janela.

## O que entrou nesta expansão

| Uso sugerido | Capturas novas |
|---|---|
| Clean | Fender Twin Vibrato Bright e Marshall JCM2000 Clean, Tim R; Bugera 333 Clean, Phillipe P. |
| Clean / Overdrive | 5152 Clean-ish, Tim R: mantém a ressalva de possível breakup da origem. |
| Overdrive / Crunch | Friedman Dirty Shirley Mini Low Drive, Sascha S; Laney GH100S Lo CrunchGain, Phillipe P; Peavey JSX Crunch sem boost, Helga B. |
| Distorção | 6534+ sem boost e JSX Ultra sem boost, Helga B; 5152 Lead sem boost, Tim R. |

Os 10 NAMs são comunitários sob **GPL-3.0**, preservados da revisão `944ca6718581c60cc5365586d2f378d740e181f3` de [NAM_models](https://github.com/pelennor2170/NAM_models/tree/944ca6718581c60cc5365586d2f378d740e181f3). Os arquivos redistribuídos são o fonte preferido disponibilizado pela coleção. Não são capturas oficiais nem modelos profissionais certificados. Nenhum conteúdo T3K/comercial restrito foi acrescentado.

Os 10 IRs completam os **21 Jester Emerald/Brutal** do espelho CC0 já utilizado: mais duas variações da Marshall 1960AX/Greenback e oito variações da Behringer BG412S modificada. Incluem posições, microfones e blends diferentes das mesmas caixas; não representam dez caixas físicas novas. Origem: [Emerald](https://www.jester-dyne-productions.com/emerald-ir-pack/) e [Brutal](https://www.jester-dyne-productions.com/brutal-ir-pack/), Bastian Karschewski / Jester Dyne Productions. Espelho fixado em `6100f85509d9cb4f4e352b0f6551c9857bd09c85` de BellyDSP. Seus cortes/fades anteriores são documentados por arquivo; o GuitarDSP preserva os WAVs recebidos, sem importar código do BellyDSP.

## Presets novos e atualização

Os **PACK 26–35** iniciam com Gain 0 dB, Master −24 dB, gate/efeitos desligados e combinações de caixa já selecionadas. As coleções têm IDs diferentes: Vol.1 permanece com 25 presets e Vol.2 acrescenta 10. Os antigos que você excluiu não reaparecem; colisões de nome preservam seu preset pessoal. Salvar/carregar/excluir continuam atuando no preset original, sem gravar o texto das etiquetas.

Todos os 69 arquivos foram verificados por SHA-256, abertos no NAM Core incluído e processados em 48 kHz. Os NAMs novos não declaram taxa de treino, por isso não se inventa uma: permanecem testados em 48 kHz. Os novos IRs são de 48 kHz; os MATCHIR antigos de 44,1 kHz continuam adaptados pelo motor. Resultado funcional não equivale a avaliação sonora com guitarra real. Os testes e perfil de custo dos 35 modelos estão em VALIDATION.md e `validation/v0.11-model-cost.csv`.

## Reconstruir os dados

Para repetir somente esta expansão no Windows/PowerShell 7: `./tools/Expand-ToneLibrary.ps1`. O script reutiliza arquivos corretos ou baixa URLs fixadas, verifica SHA-256, aplica as indicações e gera `presets-vol2.json`. A receita completa, incluindo autores, URLs, blobs Git e categorias, está em `tools/factory-expansion-v2.json`. Um cache local pode ser passado por `-CacheDirectory`, sempre com verificação de hash.

Para reconstruir desde o pack inicial, execute a receita anterior `Fetch-FactoryPack.ps1`, depois `Create-TonePack.py` (Python 3.10+) e por último `Expand-ToneLibrary.ps1`. O gerador do Vol.1 mantém seus 25 presets/ID; a expansão acrescenta os dados e presets novos. Preserve todas as licenças em `assets/factory/licenses/` ao redistribuir.

---

# Conteúdo anterior: TonePack Vol.1 — GuitarDSP 0.6

**25 modelos NAM + 24 IRs WAV + 25 presets de partida.** Seleção para comparar clean, crunch, rock, metal, stoner/fuzz e alternativas experimentais leves. Não foi feita avaliação auditiva profissional nem comparação com os equipamentos originais. Variedade de caráter e uso não é uma classificação objetiva de qualidade.

## Começar a tocar

No aplicativo 0.6, extraia **a pasta inteira** e abra `GuitarDSP.exe`. Os 49 arquivos aparecem automaticamente em **Amplificador** e **Caixa / IR**. Pare o monitor, escolha um preset **PACK 01** a **PACK 25** e clique em **Carregar**. Master inicial: −24 dB, Gain 0 dB, gate desligado. Ajuste o Master gradualmente: o volume varia entre modelos. Seus arquivos, presets e último timbre são preservados. A instalação dos presets ocorre uma vez; os que você excluir não reaparecem a cada abertura. Colisões de nome preservam seu preset pessoal.

O ZIP **TonePack-Vol1** contém apenas os dados, sem executável. Para o GuitarDSP 0.5.1: extraia, use **+ NAM** para selecionar vários arquivos em `Models/`, depois **+ IR** para os WAVs em `IRs/`. O `presets.json` documenta as combinações, mas a 0.5.1 não o importa automaticamente. Na 0.6, use os presets já incluídos.

Os modelos antigos não declaram taxa de treino; são executados e foram testados em **48 kHz**. Os experimentais declaram 48 kHz. Os IRs BestPlugins são 44,1 kHz e os demais 48 kHz; o motor os adapta ao processamento. Entrada USB 44,1 kHz e saída 48 kHz continuam suportadas pela conversão do app. Nenhum arquivo de terceiro teve pesos, taxa declarada ou áudio alterados neste pack.

## Amplificadores e origens

| Família no menu | Quantidade | Começo sugerido e origem |
|---|---:|---|
| Marshall | 4 | JCM2000 crunch, JCM900, JVM clean e OD2 red; rock/metal e comparação clean/drive. Comunitários de Tim R e Phillipe P. |
| Orange Rockerverb | 1 | Stoner/rock como ponto de partida; **captura de Axe-Fx II por Tom C**, não do amp físico. |
| ENGL | 2 | e530 + power 840 + DS1 e Savage via Axe-Fx II. A primeira cadeia inclui pedal; a segunda é modelador digital. |
| Mesa Mark IV | 1 | Riffs/solos; arquivo de Roman A chamado `LT_MESA_MARKIV_1`, **origem LT não detalhada**. Não atesta captura do hardware Mesa. |
| Friedman Dirty Shirley Mini | 2 | Clean e crunch G6 de Sascha S; alternativas para blues/rock. |
| Peavey 5150 | 1 | High gain BlockLetter de Helga B, já presente na seleção anterior. |
| Fender Twin / Vox AC15 | 2 | Clean e Top Boost de Tim R / Phillipe P, já presentes. |
| Laney GH100S | 1 | Mid gain de Phillipe P; o consumo varia conforme máquina e ajustes. |
| Sovtek MIG50 / Magnatone Super59 | 2 | Texturas alternativas, de Mikhail K e Tim R. |
| Ceriatone King Kong / Splawn Pro Mod | 2 | Modo 60s / gear 3, de George B e Tim R. |
| Driftwood Nightmare / Bugera 333 | 2 | Low gain / lead, de Tudor N e Phillipe P. |
| EXP American Clean | 1 | Experimental próprio: dinâmica mais aberta. |
| EXP British Crunch | 1 | Experimental próprio: saturação intermediária e médios. |
| EXP Brasil Solid Drive | 1 | Experimental próprio para testar drive sólido/rock. **Não é uma captura Meteoro.** |
| EXP Modern Tight | 1 | Experimental próprio: saturação mais forte e graves reduzidos. |
| EXP Desert Fuzz | 1 | Experimental próprio: compressão e assimetria mais pronunciadas. |

Os cinco **EXP** são redes LSTM pequenas com coeficientes calculados matematicamente, sem treinamento e sem medição de equipamento. Foram geradas como efeitos não lineares originais. Não há alegação de equivalência a circuitos, marcas ou capturas reais.

As 20 capturas comunitárias vêm do [repositório NAM_models](https://github.com/pelennor2170/NAM_models/tree/944ca6718581c60cc5365586d2f378d740e181f3), cujo README declara **GPL-3.0** para os arquivos. Isso permite compor o pack com os créditos e a licença incluídos; não significa que sejam capturas oficiais ou profissionais. A presença de caixa nem sempre foi documentada. Nos dois presets Axe-Fx, o CAB começa em bypass: compare ligando/desligando para evitar duas caixas em série. Se um timbre ficar abafado, faça essa comparação nos outros modelos também.

## Caixas, IRs e correspondência espectral

| Grupo | Quantidade | O que está incluído |
|---|---:|---|
| Jester Emerald | 4 | Capturas da Marshall 1960AX/Greenback, com variações de posição/microfone. |
| Jester Brutal | 7 | Capturas da Behringer BG412S modificada, combinações de falantes e blends. |
| MATCHIR BestPlugins | 6 | Respostas de correspondência espectral identificadas como Engl Retro Tube, Engl SE, Mesa Mark V, Marshall JMP2203 mod, EVH 5150 III e Laney Ironheart. **Não são apresentadas como seis caixas físicas capturadas.** |
| EXP sintéticos | 7 | 1x12 Open Bright, 2x12 Alnico Warm, 4x12 Vintage Mid, 4x12 Modern Tight, 4x12 Dark Doom, 1x10 Small Bright e 2x12 Stereo Wide. Não são gravações de caixas. |

Os IRs de estúdio Jester são de **Bastian Karschewski / Jester Dyne Productions**. A origem dos equipamentos e das sessões está nas páginas [Emerald](https://www.jester-dyne-productions.com/emerald-ir-pack/) e [Brutal](https://www.jester-dyne-productions.com/brutal-ir-pack/). Os arquivos usados vêm do [espelho BellyDSP fixado](https://github.com/SeanSnaider/BellyDSP/blob/6100f85509d9cb4f4e352b0f6551c9857bd09c85/content/manifest.json), com licença **CC0**, limite de 1 s e eventuais cortes/fades feitos por esse espelho documentados por arquivo. O GuitarDSP preservou esses bytes.

Os seis MATCHIR são de **David Fau Casquel / BestPlugins**, sob **GPL-2.0-or-later**, preservados de [Guitarix](https://github.com/brummer10/guitarix/tree/c18479644306d148985196336f1c291bcfaac632/trunk/IR/BestPlugins_Amps). Não foi incorporado código Guitarix.

Os sete EXP são FIRs próprios de 100 ms, com filtros, ressonância e reflexão curta; o último é estéreo. A norma L1 limita o ganho da convolução. A receita acompanha os dados em `tools/Create-TonePack.py`, sob MIT. Tipos e nomes 1x12/4x12 descrevem a intenção de timbre; não comprovam comportamento acústico de uma caixa física.

## Meteoro real: links para download pessoal

Encontrei opções reais, mas as páginas consultadas indicam licença **T3K**, que permite uso pessoal e dos resultados de áudio, restringindo republicação dos arquivos sem autorização do autor. Por isso **não estão no ZIP nem nos menus de fábrica**. Baixe na sua própria conta, confira os termos e use **+ NAM / + IR**. Os arquivos externos desta seção não foram baixados nem testados no app; se uma variante A2 não abrir, procure A1 Legacy.

* [Meteoro Wector III — cabeçote, Bryan Holmes](https://www.tone3000.com/tones/meteoro-wector-iii-valvestate-8100-clone-preamp-full-rig-by-bryan-holmes-amp-head-63878): opção para rock/metal, com e sem boost. O [pacote full rig](https://www.tone3000.com/tones/wector-iii-valvestate-8100-clone-4856) inclui versões com caixa; nessas, comece com CAB em bypass.
* [Meteoro Nitrous 100 G — EQ/drive](https://www.tone3000.com/tones/meteoro-nitrous-100-g-27460): outra opção de guitarra para comparar com o EXP Brasil.
* [Meteoro F-900 2024](https://www.tone3000.com/tones/meteoro-f-900-2024-47671): full rig com overdrive e falante BGT; use CAB bypass inicialmente.

## Samplers de criadores profissionais

Estas opções externas **não estão incluídas**, pois não houve autorização de redistribuição verificada. Podem exigir cadastro ou checkout gratuito. Confira os termos atuais e importe os arquivos que baixar; não usei sua conta, não fiz compras nem cadastros.

* [New Vintage Audio Demo Pack NAM](https://www.newvintageaudio.com/store/demo-pack-capture-neural-amp-modeler): anunciado gratuitamente, com seis amps, um pedal e dois IRs; inclui Fender, Marshall, Friedman, Mesa, Randall e Bogner, com opções A1/A2. Seleção para comparar clean a high gain.
* [Komposition101 Free NAM A2 Sample Pack](https://www.komposition101.com/free-nam-sample-pack/p/free-nam-sample-pack-nam): anunciado com 78 capturas DI/full rig e 17 IRs, incluindo famílias Mesa/ENGL/Friedman. Não validei seus arquivos; prefira a variante compatível com o motor incluído.
* [Forward Audio faIR Cab Sampler](https://www.forward-audio.com/free/cab-sampler): 12 IRs de suas coleções, incluindo famílias Marshall, ENGL e Recto; download requer conta gratuita. São alternativas de estúdio para comparação, sem promessa de que soarão melhor em sua guitarra.

## Presets e desempenho

Os presets do pack são pontos de partida, não timbres finais validados por audição. Para comparar, mantenha o mesmo Gain e ajuste apenas o volume final entre modelos. Comece com gate e efeitos desligados; depois salve uma cópia com seu nome. Se quiser menos consumo, teste primeiro os EXP: no ensaio sintético deste computador, ficaram perto de 6% do orçamento de tempo DSP, contra aproximadamente 17–29% nas capturas maiores. Isso exclui conversão de taxa/I/O e não mede latência total nem garante ausência de cortes em outra máquina.

Chorus, delay e reverb continuam disponíveis e persistidos nos presets; o pack não alterou seu motor. Para ajustes de reserva de áudio, veja [AUDIO-GATE.md](AUDIO-GATE.md). Resultados completos em [VALIDATION.md](VALIDATION.md) e `validation/v0.6-model-cost.csv`.

Manifesto com SHA-256, URLs fixadas, autores, taxas e classificação: `assets/factory/manifest.json`. Licenças integrais: `assets/factory/licenses/`. Os arquivos redistribuídos de terceiros permaneceram intactos; nenhum arquivo proprietário Tank-G foi utilizado.
