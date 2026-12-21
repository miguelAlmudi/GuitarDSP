# Validação 0.18.1 — Taxa real da saída e recuperação do recorder

**Problema:** a sessão do looper guardava sua taxa inicial e recusava outra saída, inclusive uma sessão vazia criada em 48 kHz ao selecionar depois a Tank-G USB em 44,1 kHz. A exceção acontecia antes de mostrar o popup, impedindo acesso aos arquivos. A decisão também usava a taxa armazenada na linha do menu, que pode estar desatualizada.

**Correção:** lê o mix format atual do endpoint ao preparar a saída; recria sessões vazias ou converte as quatro pistas offline pelo FIR existente. Preserva duração/afinação/estéreo, ciclo, transporte, quais pistas estavam tocando, níveis/mutes/Loop e revisões para o aviso de áudio não salvo. Comprimentos/posições arredondados para amostras da nova taxa. Serializa a preparação/substituição/fechamento da saída; bloqueia os controles durante a conversão e mantém a sessão anterior até concluir. Não altera o DSP da guitarra nem insere conversor contínuo no looper. Uma troca real de taxa pausa a base enquanto prepara a nova saída. O popup aparece antes de abrir WASAPI; em falha de saída, desanexa a captura, para o renderer e finaliza a gravação pendente para liberar salvamento/exportação.

**Software:** build Release sem avisos/erros (`v0.18.1-build.txt`); **128 aprovados, 0 falhas** na regressão completa (`v0.18.1-tests.txt`), incluindo **12 grupos do looper**. Novos casos cobrem 48→44,1, 44,1→48, 96→8 e 8→96 kHz, quatro pistas, erro RMS/estéreo de senoides em frequências conhecidas, preservação da sessão original/controles/ciclo/posição, gravação após converter, limite da capacidade, supressão de alias em 96→48 e arquivo .gdloop convertido. Rejeita conversão com captura ativa ou taxa fora dos limites. A conversão usa uma nova instância parada; os testes anteriores de captura/render sem alocações continuam aprovados. Não foram alteradas as DLLs nativas, algoritmos/filas de monitoramento ou dependências.

**Interface/recuperação:** smoke com perfil isolado em 560×860 e 960×1040. Simula um endpoint inexistente com três pistas prontas e uma gravação sintética de 512 frames em andamento: popup permanece visível, três pistas preservadas, quarta finalizada com 512 frames, controles de exportação habilitados e preparação desbloqueada (`v0.18.1-ui-recovery.txt`). Sem iniciar áudio nesse caso. Mantém os testes de reflow, presets, biblioteca e atalhos. Diálogos nativos de escolha de arquivo não foram automatizados.

**USB real compartilhado:** duas execuções finais com monitor, looper e outro capturador/reprodutor simultâneos, saída explicitamente muda e sem salvar áudio. O menu foi propositalmente marcado com taxa errada para testar a consulta real do endpoint. Em USBAudio2.0 a 48 kHz, adaptou sessão vazia 44,1→48 e pista/ciclo a 12000 frames; capturou nova pista de 33071 frames e segunda sincronizada de 12000, com 0 faltas/descartes. Em 2- USB-Audio a 44,1 kHz, adaptou 48→44,1 e pista/ciclo a 11025 frames; capturou 29547 e 11025 frames, com 0 faltas/descartes. A mesma saída do looper continuou nas trocas de preset e parada do monitor: 502176 frames entregues em 48 kHz e 450790 em 44,1 kHz, sem erro. Todos os pontos observados do monitor nas execuções finais registraram 0 faltas, descartes e esvaziamentos. Logs `v0.18.1-shared-final-48k.txt` e `v0.18.1-shared-final-44k.txt`. O ensaio preliminar de 44,1 kHz registrou dois esvaziamentos após restauração por NAM inválido, não repetidos no final; os logs preliminares foram mantidos.

**Limites:** conversão de 8 a 96 kHz e memória temporária para a nova sessão. Não aumenta a janela de pitch nem mede/reduz latência física. Contadores reiniciam na sessão convertida. Não houve sessão real no BandLab, avaliação auditiva, calibração do alinhamento físico das camadas ou teste de estabilidade longa. Nenhuma taxa/volume padrão do Windows ou dado pessoal foi alterado. Modelos, IRs, presets e licenças preservados. Guia atualizado: [RECORDER.md](RECORDER.md).

---

# Validação 0.18 — Recorder / looper de quatro pistas

Data: **19 de dezembro de 2026**. Implementação própria com cópia opcional do WET final e saída WASAPI compartilhada separada. A reprodução não é reprocessada pelo novo preset e a instância do looper permanece aberta durante as recargas do monitor. Não altera os algoritmos DSP, períodos ou planejamento das filas da guitarra.

**Build/regressão:** build Release sem avisos/erros (`v0.18-build.txt`). Regressão completa: **125 aprovados, 0 falhas** (`v0.18-tests.txt`). Após finalizar o cabeçalho WAV e a validação antecipada dos metadados, os nove grupos do recorder foram reexecutados: **9 aprovados, 0 falhas** (`v0.18-looper-tests.txt`). Cobrem estéreo wet sem realimentação das outras pistas, quatro canais, mute/volume/one-shot, ciclo sincronizado/espera, parada antecipada com silêncio, capacidade, perda de fonte, reutilização sem áudio antigo, incompatibilidade de taxa, blocos 73/128 equivalentes, limite do mix e nenhuma alocação gerenciada no trecho aquecido de captura/render. Arquivos .gdloop e WAV validam roundtrip/ciclo/ganhos, leitura interoperável por NAudio e rejeição de metadados inválidos/comprimentos excessivos antes de alocar áudio.

**Custo offline do mixer:** quatro pistas estéreo, 48 kHz, blocos de 128; 6000 blocos após aquecimento. Média **0,004245 ms**, p95 **0,004200 ms**, maior bloco **0,035500 ms**, **0 bytes gerenciados** no trecho medido (`v0.18-looper-profile.txt`). Não inclui o encoder, WASAPI, DSP da guitarra, interface gráfica ou custo de salvar arquivos; não é medida de latência física nem CPU total.

**Interface WPF:** passou em 1920×1040, 960×1040 e 560×860, incluindo regressão dos 50 knobs, reflow/rolagem, biblioteca, presets e atalhos. O popup foi exercitado em 540×620 e 820×790, com quatro pistas sintéticas, volume/mute/loop e bloqueio de gravação sem monitor; fechar preservou as pistas e o preset. Logs `v0.18-ui-*.txt`. Nenhuma alteração no perfil pessoal. Diálogos nativos de escolha de arquivo não foram automatizados; os formatos e operações de arquivo foram testados diretamente.

**USB compartilhado:** USBAudio2.0, entrada/saída 48 kHz; monitor e segundo capturador/reprodutor compartilhados, além do novo renderer do looper. Teste explicitamente mudo, sem áudio salvo. Primeira pista: **32342 frames**, segunda sincronizada: **32342 frames**; captura do recorder com **0 faltas/0 descartes**. A mesma instância de saída do looper avançou por **494016 frames** durante mudanças de preset, busca/categorias, falha de NAM com restauração e parada do monitor, sem erro reportado. Todos os pontos observados do monitor registraram **0 faltas, 0 descartes e 0 esvaziamentos** (`v0.18-looper-shared.txt`). Isso verifica continuidade de entrega e independência do reprodutor; não mede audibilidade de cortes, alinhamento físico das camadas, underruns internos do novo renderer ou estabilidade longa. Não foi executada uma sessão real do BandLab nem medida latência física.

**Limites:** 60 s/pista, buffers em RAM (~88 MiB a 48 kHz), uma captura por vez, sem overdub/undo/BPM/MIDI/time-stretch. A sessão exige saída na mesma taxa. Preset durante captura finaliza a pista; a reprodução pronta continua. Não há autosave ou compensação de latência calibrada. Salvamento/exportação ocorre fora do áudio, podendo gerar carga de CPU/GC. Instruções completas em [RECORDER.md](RECORDER.md).

**Conteúdo preservado:** 45 NAMs, 40 IRs, 61 presets, mesmas licenças e bytes de fábrica; nenhuma nova captura ou dependência. NAM SHA256 `d46229152e951e8458a5f61df1338adc6628074be8048cba2e07c87947213a38`; Pitch ABI 3 `92dacd3ea456fe970a3fadbbd0e7ebc68588c089ecd17b1f83353ef58bb9271d2`. O main engine só recebe o tap opcional para a fila de gravação; loops entram pelo mixer compartilhado do Windows.

**Pacote local:** publicação Windows x64 dependente do Desktop Runtime 10, testada em 960×1040 com perfil isolado e sem áudio (`v0.18-package-smoke.txt`). Os 98 arquivos de fábrica foram comparados por SHA256 com a fonte, sem divergências. Guias, imagem do recorder e licenças acompanham a distribuição.

---

# Validação 0.17 — Biblioteca visual e alto ganho

Data: **19 de dezembro de 2026**. Seletores maiores para AMP, Caixa/IR e Presets, com categorias, busca sem distinção de acentos/caixa, detalhes, confirmação/cancelamento e ícones vetoriais próprios. Listas virtualizadas e desenhos congelados em cache; metadados preparados ao recarregar a biblioteca. A navegação não abre um NAM ou IR para exibir uma linha. Filtros de presets e navegação por setas preservados. Categorias dos IRs indicam combinações e podem se sobrepor; Multi dos presets conserva o significado anterior.

**Regressão:** 116 testes aprovados, 0 falhas (`v0.17-tests.txt`). Build Release final sem avisos/erros (`v0.17-build.txt`). Após ajustar apenas os níveis iniciais dos dez presets novos, foram reexecutados os três grupos do navegador/níveis e oito grupos do pack, todos aprovados (`v0.17-browser-tests.txt`, `v0.17-pack-tests.txt`). Verificam filtros/busca/identidade, classificação desconhecida sem adivinhação pelo nome, preservação de aliases, migração idempotente, colisões e exclusões pessoais, integridade e abertura nativa dos 85 assets, persistência de presets e processamento dos novos timbres.

**Conteúdo:** mais dez NAMs do acervo GPL-3.0 já utilizado e seis WAVs Match IR de David Fau Casquel / BestPlugins sob GPL-2.0-or-later. Revisões/objetos Git e checksums fixados, autoria/licenças mantidas. Match IR significa correspondência espectral; não documenta caixa física específica nem acrescenta um modelo NAM daquele equipamento. Total de **45 NAMs, 40 IRs e 61 presets**, sem contar Drive básico/IR demo. Novos presets HG em coleção separada, sem regravar os 51 anteriores. Detalhes e fontes em [LIBRARY.md](LIBRARY.md); reprodução dos downloads em `tools/Expand-HighGainLibrary.py`.

**Níveis dos dez presets HG:** cada um processou 2 s da mesma frase sintética, a 48 kHz e blocos 128, sem pitch/filtros extras, usando seus NAM/IR reais. E2/A2/D3/G3 a cada 250 ms, componentes harmônicas 1/0,3/0,12, amplitude base 0,04 com decaimento exponencial. Inicialmente havia diferença de cerca de 16 dB entre casos; o Master de cada preset foi ajustado em passos de 0,5 dB. Na execução final: saída finita e não silenciosa, **0 clipping contado**, maior pico 0,087921, RMS entre **−33,244 e −32,758 dBFS**, faixa aproximada 0,49 dB nesse estímulo. Gain/Volume, NAMs e IRs não foram alterados para essa calibração. Não garante nível percebido igual com outra guitarra ou articulação. Dados: `v0.17-highgain-levels.csv`; primeira medição preservada em `v0.17-highgain-levels-initial.csv`.

**Custo offline:** todos os 45 NAMs foram medidos com o mesmo IR Jester Emerald Patch 1, em 48 kHz/128, Master −24 dB, demais efeitos sem wet, após aquecimento de 100 blocos e 300 blocos medidos por modelo. Os dez novos tiveram médias de **0,555–0,772 ms/bloco**, aproximadamente 20,8–28,9% do orçamento de 2,667 ms; maior pico entre eles 1,403 ms. O Laney é mais caro que vários outros modelos, assim como as variantes Laney anteriores. Saídas finitas. Não é CPU total, latência física ou garantia sob toda carga; IRs/efeitos diferentes podem custar mais. Dados: `v0.17-model-cost.csv`; comando `--pack-profile`.

**Interface WPF:** aprovada em 1920×1040, 960×1040 e 560×728; confirmação/cancelamento dos três seletores, aplicação integral de preset HG, categorias compactas, lista vazia, detalhes, presets, filtros, setas, teclado/LEDs e os 50 knobs preservados. Ícones diferenciam amp/preset, clean/crunch/distorção/fuzz/multi e caixa 1x/2x/4x versus resposta espectral; são desenhos ilustrativos, não imagens dos equipamentos. Verificados resize/rolagem/overlays e ausência de cortes/sobreposição do painel. Perfis de teste separados dos dados pessoais. Logs `v0.17-ui-*.txt`; execuções finais identificadas por `ui-final`.

**Ensaio USB compartilhado com o menu aberto:** captura/saída USBAudio2.0 em 48 kHz, IAudioClient3 compartilhado, período real 480 frames, capacidade 1056, reserva 10 ms. Outra captura/reprodução compartilhada simultânea, saída de teste muda e nenhum áudio salvo. Afinação digital em Ao vivo registrou 783 amostras de buffering de referência. Verificados iniciar A, carregar B com reinício, atualizar C sem reinício, abrir o seletor e alternar busca/categorias 12 vezes, falha de NAM inválido com restauração e retorno a A. Na navegação, a instância de áudio e os parâmetros foram mantidos; captura/reprodução e segunda captura avançaram. **0 faltas, 0 descartes e 0 esvaziamentos** em todas as observações registradas. Log: `v0.17-browser-audio.txt`. É teste funcional curto; as pausas deliberadas ao trocar AMP/IR não são medidas pelos contadores da nova sessão. Não foi executado o BandLab real nem medida a latência física ou estabilidade longa.

**Motor preservado:** nenhum arquivo de `Core/Audio`, `Core/Dsp` ou `native` foi alterado em relação à 0.16. Filas, períodos, proteção, resampling, pitch/afinação Ao vivo e efeitos mantêm a implementação anterior. NAM SHA256 `d46229152e951e8458a5f61df1338adc6628074be8048cba2e07c87947213a38`; Pitch `92dacd3ea456fe970a3fadbbd0e7ebc68588c089ecd17b1f83353ef58bb9271d2`. Não foi instalado driver ou configurado loopback. Os testes sustentam preservar o percurso de áudio; não provam desempenho idêntico entre modelos de custos diferentes ou ausência de qualquer atraso/corte sob toda carga.

**Pacote:** o aplicativo publicado passou pelo smoke WPF em 960×1040, com perfil isolado e sem iniciar áudio (`v0.17-package-smoke.txt`). Seus 98 arquivos de fábrica foram comparados por SHA256 com a árvore fonte, sem divergências. Guias, imagens e licenças acompanham o aplicativo.

---

# Validação 0.16 — Resposta ao vivo e dispositivos USB

Data: **18 de dezembro de 2026**. Modo global **Ao vivo · experimental**, desligado inicialmente, persistido em LastAudio e fixo por sessão. A escolha Qualidade/Rápida dos presets fica preservada. Sem Ao vivo, os perfis anteriores continuam ativos. As filas, a proteção, o resampling e a DLL NAM não foram alterados; WASAPI permanece compartilhado. Não foi instalado driver nem configurado loopback.

**Software:** 113 testes aprovados, 0 falhas; build Release final com 0 avisos/erros. Sete grupos novos cobrem migração/persistência sem alterar presets, pareamento único com rejeição de nomes/containers ambíguos ou genéricos, impulso neutro nos cinco rates suportados, espectros de notas/acordes com blocos 73/128, resposta real a ataques sintéticos, transições/repouso/alocações e resposta do Filter Lab. Logs: `v0.16-build.txt`, `v0.16-tests.txt`, `v0.16-live-response.txt`.

**Pitch:** análise 4096, síntese 512/hop 256, âncora 7/8, uma instância compartilhada para afinação/Up/Drop no modo Ao vivo. Referência incluindo quantum de automação: **783 amostras / 16,31 ms a 48 kHz**. Os perfis anteriores permanecem 1295/26,98 ms (Up/Drop e afinação Rápida) e 2319/48,31 ms (Qualidade). A referência foi verificada por impulso neutro em 8/44,1/48/96/192 kHz, mas não substitui uma medição de transientes ou latência física.

Ataques gaussianos, sigma 240 amostras em 48 kHz, pico RMS em janela de 256 amostras; afinação estabilizada, comparação com o perfil Rápida anterior:

| Sinal / transposição | Rápida anterior | Ao vivo |
|---|---:|---:|
| 82,41 Hz / −4 st | 26,75 ms | 20,44 ms |
| 82,41 Hz / −2 st | 26,71 ms | 21,19 ms |
| 82,41 Hz / +12 st | 28,33 ms | 16,96 ms |
| 440 Hz / −4 st | 28,02 ms | 17,42 ms |
| 440 Hz / −2 st | 27,46 ms | 16,77 ms |
| 440 Hz / +12 st | 27,35 ms | 16,94 ms |

Vinte casos espectrais: 44,1/48 kHz × −12/−4/−2/+7/+12 st × nota E2/acorde E2–A2–C#3. Maior erro entre os picos procurados: **7,14 cents**. Mesmo resultado por partição 73/128. Isso verifica componentes das notas escolhidas, não transparência perceptual, intermodulação de todo acorde ou ausência de artefatos. A síntese mais recente pode alterar timbre e nível: no estímulo de três senos de amplitude 0,03 cada, o maior pico de saída foi 0,205. Compare com Master baixo. Não há formantes preservados, reconhecimento automático de acordes ou retuning individual de cordas.

**Filter Lab:** ataque 0,5 ms e uma suavização de movimento de 2 ms, com o modo antigo preservado quando Ao vivo está desligado. Teste de degrau de amplitude de seno de 400 Hz, corte-base 300 Hz, mix 100%, critério RMS de 10 ms até permanecer dentro de 10% do nível final: **47,81 → 15,08 ms**. É tempo de acomodação do filtro, não atraso de transporte. Oito modos em Q máximo permaneceram finitos; processamento estável sem alocação gerenciada no trecho testado. MonoSynth inicia na primeira estimativa válida e acompanha mais rapidamente; continua monofônico/experimental, sem teste perceptual com guitarra real.

**Custo de execução offline:** 18 cenários, Peavey JSX Ultra + Jester Brutal Blend 6, 3 s de estímulo por caso, blocos 128 a 48 kHz, após aquecimento com sinal. Dados completos em `v0.16-effects-profile.csv` e código reproduzível em `LiveResponseProfile.cs`. Médias por bloco nesta amostragem:

| Cenário | Rápida anterior | Ao vivo |
|---|---:|---:|
| Up isolado | 0,701 ms | 0,805 ms |
| Afinação isolada | 0,920 ms | 0,878 ms |
| Todos, mix completo | 0,856 ms | 0,849 ms |
| Todos, mixes parciais / quatro vozes | 1,208 ms | 1,157 ms |

Não é uma redução universal de CPU: o Up passa a usar análise longa no modo Ao vivo. Picos chegaram a 2,693 ms no caso Ao vivo com quatro vozes, acima de um bloco de 2,667 ms; por isso a proteção das filas foi mantida. São tempos de execução sujeitos ao agendamento/carga do PC, não latência física nem comparação controlada de hardware. A execução final registrou 0 bytes gerenciados no trecho medido dos 18 casos. O ensaio inicial com aquecimento só em silêncio detectou 128 bytes em um caso e foi interrompido; seu log foi preservado em `v0.16-effects-profile-initial.txt`. O ensaio final separa a contagem dentro das chamadas e a total, após aquecimento também com sinal; não se atribui uma causa não comprovada aos 128 bytes iniciais.

**Drivers USB e ensaio compartilhado real:** consulta read-only em `v0.16-usb-devices.txt`. USBAudio2.0 (entrada/saída 2 ch) e 3- USB Audio Device (entrada 1 ch/saída 2 ch) retornaram 48 kHz, mínimo/padrão/máximo de **480 frames / 10 ms**, passo 480. Os nomes genéricos não identificam sozinhos a marca. Seis sessões de 10 s (60 s de streaming medido): USBAudio2.0 → USBAudio2.0 e USBAudio2.0 → 3- USB Audio Device, com solicitações 0/128/−1. Todas aceitaram período 480 e capacidade 1056 frames, sem fallback. O caso 128 usa consulta periódica sem wakeups dos eventos para verificar esse caminho também.

Peavey JSX Ultra + IR, 13 módulos habilitados, afinação/Up/Drop com mixes 50%, demais efeitos e afinador ativos, gate bypass, reserva adicional 0 ms. Outra captura/reprodução compartilhadas permaneceram abertas simultaneamente. Saída de teste muda; nenhum áudio capturado foi salvo. **0 faltas, 0 descartes, 0 esvaziamentos de saída nas seis sessões**; uma descontinuidade indicada pelo driver em cada sessão. GC delta 0/0/0 durante o streaming observado. Pior bloco DSP 7,325 ms e pior intervalo de serviço 6,546 ms, absorvidos pelas filas nesse ensaio. Logs `v0.16-usb-paired-reserve0.txt` e `v0.16-usb-mixed-reserve0.txt`.

Esse teste não abriu o BandLab real nem mediu áudio físico, cortes percebidos, gravação wet em outro aplicativo ou estabilidade prolongada. Não há garantia de que reserva 0 ms permaneça estável em toda carga. O padrão continua 10 ms; a preferência já salva do usuário não foi alterada. USB não elimina o buffering do pitch.

**Interface WPF:** aprovada em 1920×1040, 960×1040 e 560×728. Mantidos 50 knobs, reflow/rolagem, overlays, filtros, navegação/presets e teclas/LEDs. A nova opção foi persistida separadamente, sem alterar o tom ou a preferência do preset; verificados os mostradores, bloqueio durante preparação, contexto de teclado e seleção opcional da saída correspondente. Perfis de teste isolados, sem escrever os presets pessoais; não foi iniciado áudio nesses testes visuais. Logs `v0.16-ui-*.txt`.

**Conteúdo/licenças:** mesmos 35 NAMs, 34 IRs e 51 presets, incluindo o pack Vol.3 anterior. Sem nova dependência ou compatibilidade proprietária. Pitch ABI 3, SHA256 `92dacd3ea456fe970a3fadbbd0e7ebc68588c089ecd17b1f83353ef58bb9271d2`. NAM ABI 2 intacta: `d46229152e951e8458a5f61df1338adc6628074be8048cba2e07c87947213a38`. Guia de execução/comparação: [USB-LIVE.md](USB-LIVE.md).

O aplicativo publicado passou novamente pelo smoke WPF em 960×1040 (`v0.16-package-smoke.txt`). Seus 81 arquivos de fábrica foram comparados por hash com a árvore fonte; ambas as DLLs nativas publicadas têm os hashes acima.

---

# Validação 0.15 — Filtros, categorias e receitas de bandas

Data: **18 de dezembro de 2026**. Acrescenta filtros persistidos de Limpo, Overdrive/Crunch, Distorção, Multi/versátil, Fuzz e Sem tipo. Os grupos são separados; Multi significa mais de uma categoria de timbre, não a quantidade de pedais. As escolhas são combinadas por OR e aplicadas ao menu e à navegação ←/→. Filtrar não chama o motor nem aplica um preset; um timbre ativo oculto fica identificado como FORA DO FILTRO. Lista vazia desabilita carregar/anterior/próximo, sem trocar o áudio. A categoria opcional salva no preset prevalece sobre a indicação pelo AMP; Auto continua com a curadoria/hash anteriores, sem adivinhar tipos pelo nome.

**106 testes de software aprovados, 0 falhas**, build Release com 0 avisos/erros. Cinco grupos novos cobrem a tabela de 64 seleções × 16 combinações de categorias, metadata explícita/fallback/desconhecida, persistência de notas/filtros inclusive Nenhum, defaults legados, rejeição atômica de categoria inválida, instalação única da coleção BAND, colisões pessoais, exclusões e execução dos 16 timbres no DSP. A regressão inclui os 101 testes anteriores. Logs em `v0.15-build.txt` e `v0.15-tests.txt`; `v0.15-presets.txt` é um extrato dessa execução final.

**Interface WPF real:** aprovada em 1920×1040, 960×1040, 683×728 e 560×728. Verificados filtros Limpo/Distorção, limites da navegação filtrada, primeiro resultado após ocultar o ativo, lista vazia, rótulo de preset oculto, seleção Nenhum persistida e salvar uma categoria fora do filtro sem trocar o som. Preserva uma classificação Multi específica ao carregar o editor. O contexto dos filtros permite o uso normal de Espaço nos checkboxes, sem capturar o pitch. Notas longas usam tooltip com quebra de linha. Foram mantidos os 50 knobs, resize/rolagem, presets e teclas/LEDs anteriores. Perfis de teste isolados, sem escrever os presets pessoais. Logs `v0.15-ui-*.txt`.

**Coleção de bandas:** 16 receitas originais, sem novos NAMs/IRs. Metallica e Pantera recebem clean, distorção de ritmo e solo; Green Day e Offspring recebem crunch/distorção. Extras: Nirvana clean/distorção, AC DC crunch, Alice in Chains clean/distorção e Linkin Park distorção. Notas informam substituições reais do pacote e ausência de captura/preset oficial do artista. Há referências pesquisadas em [BAND-PRESETS.md](BAND-PRESETS.md). São interpretações de partida, não comparação validada com discos ou rigs.

**Processamento e níveis:** cada receita abriu seus NAM/IR reais, executou 2 s de frase sintética a 48 kHz/128 frames e produziu saída estéreo finita, não silenciosa, sem clipping contado. A frase alterna 82,4069/110/146,8324/195,9977 Hz a cada 250 ms, com componentes harmônicas 1/0,3/0,12 e envoltória exponencial de ataque/decay. A amplitude base é 0,04. O RMS estéreo final ficou entre **−31,156 e −27,533 dBFS**, variação de aproximadamente 3,62 dB nesse sinal; maior pico linear **0,164425**. Os níveis foram ajustados após observar diferenças muito grandes na primeira receita. Esses valores não garantem volume percebido igual com outra guitarra, nível de entrada, música ou articulação; ajuste Gain e Volume/Master. Dados finais: `v0.15-band-levels.csv`.

Todas as 16 receitas começam com transposição digital/pitches criativos desligados; buffering de pitch medido no DSP foi **0 amostras**. O wah do solo Metallica está armado, em repouso até a tecla. Master inicial fica entre −36 e −18 dB. A categoria Clean é intenção editorial e base de modelo clean; não é medição/garantia de THD com qualquer entrada ou captador.

**Migração/conteúdo:** coleção separada `guitardsp-band-starters-v0.15-20261218`, instalada uma vez. Colisões pessoais e deletes são preservados, os 35 presets anteriores não são regravados, e LastTone/LastPresetName/áudio/filtros permanecem intactos na instalação. Biblioteca final: **35 NAMs, 34 IRs, 51 presets**. Os hashes dos 69 assets e as duas DLLs nativas são os mesmos da 0.14; não houve mudança no motor, filas, resampling, WASAPI ou algoritmos DSP. Categoria/notas/filtros são campos opcionais locais, compatíveis com leitura de estados antigos. Gerador reproduzível em `tools/Create-BandPresets.mjs`.

**Limites:** não houve audição com guitarra real, comparação sonora com artistas, nova medição de latência física, sessão no BandLab ou novo ensaio WASAPI nesta revisão. Os testes de hardware da 0.14 abaixo são históricos; não demonstram ausência de cortes com qualquer combinação dos novos presets. Filtros e categorias não acrescentam efeitos ao áudio; o custo dos timbres depende dos modelos e efeitos ligados. Os limites da afinação Rápida e a pausa ao trocar AMP/IR continuam os documentados anteriormente.

---

# Validação 0.14 — Navegação e carregamento de presets

Data: **17 de dezembro de 2026**. Setas locais ←/→ e botões ◀/▶ no cabeçalho carregam o preset anterior/próximo na ordem do menu, com retorno circular. Carregam AMP, IR, níveis, EQ, gate, pedais, mixes e afinação digital juntos, sem enviar os valores intermediários de cada knob ao monitor. O cabeçalho indica número/nome e EDITADO. A seleção ativa é persistida separadamente; carregar não sobrescreve os timbres salvos. Estados antigos continuam legíveis.

**101 testes de software aprovados, 0 falhas**, build Release com 0 avisos/erros. Os três grupos novos verificam listas vazias/unitárias/sem seleção, ambos os limites circulares e percursos repetidos; decisão de reiniciar somente para recursos de sessão (AMP/IR/perfil Qualidade/Rápida), considerando os defaults antigos; persistência do último preset sem substituir o conteúdo salvo ao editar o timbre atual. A regressão inclui as 98 verificações anteriores, filas, conversão de taxas, NAM/IR, afinação e demais efeitos. Logs: `validation/v0.14-build.txt`, `v0.14-presets.txt` e `v0.14-tests.txt`.

**Interface real WPF:** aprovada em 1920×1040, 960×1040, 683×728 e 560×728. Eventos PreviewKeyDown reais verificam carregamento completo pela seta direita; testes de esquerda/circularidade, preset ausente, seleção persistida, marca de edição e proteção de campos/listas/knobs/modificadores/segundo plano foram executados. Segurar a tecla não repete o carregamento; chamadas durante busy são consumidas sem outra troca. Botões/nome permanecem no cabeçalho, sem corte nas larguras testadas. Os 50 knobs, reflow, rolagem, teclas e LEDs de Pitch/Drop/Wah foram preservados. Todos os perfis são isolados, sem escrever presets pessoais. Logs `v0.14-ui-*.txt`.

**Troca com monitor ativo — ensaio funcional mudo:** entrada USB-Audio em 44,1 kHz/2 canais e saída USB Audio Device em 48 kHz/2 canais; DSP 48 kHz, reserva 10 ms, período pedido padrão. Driver aceitou 441 frames na entrada e 480 na saída, em IAudioClient3 compartilhado. Outro capturador e outro reprodutor compartilhados ficaram abertos durante toda a sequência. A saída do app e do segundo reprodutor foram mudas; nenhuma captura foi salva.

Sequência aprovada na própria interface: iniciar A (Fender Twin + IR Emerald); passar a B (JCM2000 + IR Brutal + afinação Rápida), criando outra sessão; passar a C (mesmos recursos, Gain/EQ/Chorus diferentes), mantendo a mesma instância do motor; tentar NAM inválido `{}`, restaurando C e retomando o monitor; voltar a A. Após cada etapa, 700 ms de observação confirmaram captura/reprodução em andamento, saída zero e novos dados no mesmo segundo capturador. Nos cinco pontos observados: saída esvaziada 0, underflows 0, descartes 0. Relatório: `v0.14-preset-audio.txt`.

**Isso não é troca sem interrupção:** trocar AMP, IR ou perfil para/reabre o monitor e causa uma pausa de preparação. Os contadores recomeçam em cada nova sessão; seus zeros não medem nem ocultam essa pausa deliberada. A duração da pausa não foi medida fisicamente. O teste funcional curto não substitui um teste prolongado de estabilidade. As mudanças só de controles não fecham a sessão; os efeitos mantêm seus históricos/caudas. Arquivo ausente ou controles inválidos são rejeitados antes de parar o motor. Falha de abertura de um arquivo existente aciona restauração; se esta também falhar, o monitor fica parado com erro. Fechamento da janela aguarda a troca pendente antes de finalizar o áudio.

O ensaio de hardware usou um perfil de teste com caminho curto: uma tentativa inicial dentro do caminho longo do checkout não abriu o NAM. O backend NAM distribuído pode rejeitar caminhos muito longos; esse limite não foi alterado nesta revisão. A comparação de presets antigos no teste foi normalizada para os defaults reais do painel.

**Limites e conteúdo:** não houve audição de guitarra, medição física de latência, sessão no navegador BandLab ou teste de queda do dispositivo USB durante rollback. A coexistência foi exercitada com clientes WASAPI adicionais. O modo experimental de afinação Rápida e seus limites de CPU/timbre da 0.13.1 abaixo permanecem. Nenhum algoritmo DSP, DLL nativa, buffer de áudio, licença ou arquivo do pack mudou: 35 NAMs, 34 IRs e 35 presets. Guia de uso e reprodução em [PRESETS.md](PRESETS.md).

---

# Validação 0.13.1 — Opção de resposta rápida da afinação digital

Data: **17 de dezembro de 2026**. Acrescenta Resposta **Qualidade / Rápida · EXP**, persistida no preset e escolhida antes de iniciar o monitor. Qualidade é o default dos JSONs antigos e mantém o algoritmo da 0.13. Rápida conserva a análise longa (4096 em 48 kHz), mas desloca a região de reconstrução e sua âncora de fase de 1/2 para 3/4 da análise. A síntese continua 512/hop 256 e a automação 16 amostras. **Referência do software: 2319→1295 amostras, 48,31→26,98 ms a 48 kHz.** A UI bloqueia a mudança de resposta durante o monitor; a configuração nativa é fixa por sessão, sem alocação/reinicialização no laço de áudio. Não há detecção de acorde nem troca automática de perfil.

**98 testes de software aprovados, 0 falhas**, build Release com 0 avisos/erros. Os seis grupos novos cobrem migração de estado/preset, perfil inválido, delay neutro nativo exato em 8/44,1/48/96/192 kHz, aplicação do perfil à cadeia real, particionamento 73/128 com saída idêntica, transientes, rampas/bypass, quatro vozes parciais, valores finitos e zero alocação gerenciada após o aquecimento. As regressões incluem as filas, conversão de taxas/relógios, NAM/IRs e demais pedais. Logs em `validation/v0.13.1-build.txt` e `v0.13.1-tests.txt`.

**Precisão sintética:** notas isoladas e acorde simultâneo E2/A2/C#3, com fases iniciais diferentes, transpostos −1/−2/−4 st a 44,1/48 kHz. Maior desvio de pico interpolado: **1,46 cents** entre os casos rápidos medidos. Isso não demonstra qualidade perceptual com guitarra real. A janela curta de análise 2048 foi descartada como substituição geral: na exploração do mesmo acorde produziu desvios de dezenas de cents. A opção rápida distribuída mantém análise 4096 a 48 kHz.

**Ataques:** seno com envoltória gaussiana (sigma 240 amostras em 48 kHz), pico RMS em janela de 256 amostras. Up/Drop desligados, afinação estabilizada antes do ataque. Comparação pelo mesmo critério:

| Nota / transposição | Qualidade | Rápida |
|---|---:|---:|
| E2 / −2 st | 50,48 ms | 26,71 ms |
| E2 / −4 st | 52,98 ms | 26,75 ms |
| A4 / −2 st | 48,88 ms | 27,46 ms |
| A4 / −4 st | 49,23 ms | 28,02 ms |

São respostas daquele sinal/critério, **não latência física da guitarra**. O ganho de tempo ficou entre 21,21 e 26,23 ms nesses ensaios. A resposta posterior também altera a reconstrução de transientes/timbre; não se promete equivalência auditiva ao modo Qualidade nem afinação individual de cordas.

**Perfil offline**, Marshall JCM2000 + Jester Brutal Blend 6, 48 kHz/128, aquecimento 1000 blocos e 3750 medidos por cenário: afinação Qualidade média 0,8397 ms/p99 1,6832 ms; Rápida média **0,8532 ms/p99 2,0144 ms**. Todos os efeitos com mixes parciais rápidos: média **1,1554 ms**, p99 **2,4942 ms**, máximo **3,4678 ms**, 43,3% do orçamento médio. Zero bytes gerenciados alocados no laço medido; heap nativa não foi medida. O caso de afinação rápida isolada registrou um pico de **33,3658 ms** de tempo decorrido. A causa desse pico não foi isolada, e médias baixas não garantem cumprimento dos prazos. A sessão da 0.13 do usuário continuava aberta durante os testes; não foi tratada como ambiente exclusivo de benchmark. A opção reduz buffering, **não promete reduzir CPU**. CSV/log completos preservados em `v0.13.1-pitch-cost.csv` e `v0.13.1-performance.txt`.

**Interface WPF:** testes aprovados em 1920×1040, 960×1040, 683×728 e 560×728. Novo seletor/valor, salvar e recuperar perfil rápido, menus compatíveis, 50 knobs, resize/rolagem, teclas/LEDs e mostrador conferidos com dados isolados. Captura em meia tela inspecionada. Nenhum preset pessoal foi escrito.

**Áudio compartilhado e limites:** filas, reserva, alvo de saída, controle de relógios e agendamento são os mesmos da 0.13. Só o aquecimento passa a respeitar o perfil escolhido. **Não foi repetido o ensaio WASAPI de hardware nesta revisão**, para não abrir mais fluxos durante o uso do aplicativo pelo usuário. Os resultados de nove sessões da 0.13 abaixo são históricos, não validação física do novo pitch. Não houve audição de guitarra, medição de ida/volta nem sessão de teste no BandLab. Recomenda-se comparar a opção experimental com Qualidade na configuração real e acompanhar os contadores de saída.

GuitarDsp.Pitch.dll passa para **ABI 2**; extraia o pacote inteiro. A DLL NAM não mudou: SHA-256 `D46229152E951E8458A5F61DF1338ADC6628074BE8048CBA2E07C87947213A38`. Dependências nativas continuam KERNEL32/msvcrt; sem nova dependência externa. Pack/licenças preservados: 35 NAMs, 34 IRs e 35 presets.

---

# Validação 0.13 — Entrega de áudio separada e pitch compartilhado

Data: **16 de dezembro de 2026**. Captura/reprodução e DSP agora executam em trabalhadores separados, ligados por filas SPSC pré-alocadas. A reserva protege áudio wet pronto; a captura, o processamento em trânsito e as duas saídas de fila entram no controle de relógio na linha de tempo do I/O. O monitor inicia a reprodução somente depois de preparar áudio. O modo continua WASAPI compartilhado, sem driver virtual ou mudança nas configurações do Windows. Arquitetura, alvos e método em [AUDIO-PERFORMANCE.md](AUDIO-PERFORMANCE.md).

**92 testes de software aprovados, 0 falhas**; build Release sem avisos/erros. Incluem saturação/wrap e acesso simultâneo às filas, 200 mil frames estéreo sem perda, ausência de alocação gerenciada no laço aquecido, precisão de transposição, mixes parciais, rampas/retorno, cancelamento Up/Drop, persistência e regressões dos outros efeitos. As simulações de duplex com entrega assíncrona e pausas DSP de 8 ms cobrem 44,1→48, 48→44,1 e 48→48 kHz durante 60 s simulados por caso: nenhum esvaziamento, underflow ou descarte, com correções finais de 499,9/−499,5/0,0 ppm para relógios impostos de +500/−500/0 ppm. Após o ajuste final da proteção da saída com reserva zero, os quatro grupos `--duplex-only` foram novamente aprovados.

**Ensaio WASAPI final — 9 sessões, 120 segundos ao todo:** entrada USB 3 mono e saída USB 3 estéreo, ambas em 48 kHz, com período real de 480 frames e capacidade de 1056 frames. Marshall JCM2000 crunch + IR, afinação/Up/Drop simultâneos com mixes parciais (até quatro vozes), demais pedais e afinador ativos. Gate em bypass; 13 módulos habilitados. A saída foi mantida muda, sem salvar áudio. Uma segunda captura e uma segunda reprodução compartilhadas ficaram abertas simultaneamente no mesmo processo.

| Reserva | Sessões mínimo / 128 / padrão | Alvo captura / wet | Saída inicial | Esvaziamentos / underflows / descartes |
|---|---|---|---|---|
| 0 ms | 3 × 20 s | 160 / 512 frames | 1056 frames | 0 / 0 / 0 |
| 10 ms | 3 × 10 s | 160 / 992 frames | 576 frames | 0 / 0 / 0 |
| 20 ms | 3 × 10 s | 160 / 1472 frames | 576 frames | 0 / 0 / 0 |

Todos os pedidos usaram o período realmente aceito de **480**, inclusive a seleção de 128. As rodadas de mínimo/padrão usaram eventos; a rodada de 128 exercitou o fallback de consulta. Com 10/20 ms, a proteção da saída pôde crescer automaticamente conforme os atrasos observados, sem ultrapassar a capacidade do driver. Houve uma descontinuidade reportada por abertura, zero erros fatais e delta de GC 0/0/0 em todas essas sessões. A segunda captura recebeu dados em todos os casos. Os logs finais são `v0.13-audio-reserve0-final.txt`, `v0.13-audio-reserve10.txt` e `v0.13-audio-reserve20.txt`.

O ensaio exploratório `v0.13-audio-reserve0.txt` teve **um esvaziamento em 10 s** quando a saída também começava reduzida sem reserva. A correção final conserva o alvo original de saída nessa opção; a repetição de três sessões de 20 s acima passou. O log de falha foi preservado. Nos testes de zero reserva finais, o pior bloco DSP chegou a 9,652 ms e o pior atendimento de I/O a 6,630 ms: separar a entrega protege contra picos, mas não elimina o custo nem oferece garantia para qualquer carga, driver ou duração.

**Pitch e afinação:** uma única análise compartilhada substitui três processadores em série. Up/Drop mantêm análise 2048, afinação 4096 a 48 kHz; a síntese central usa 512 e hop 256, com phase locking. Referência de buffering, incluindo automação de 16 amostras: **1295 amostras / 26,98 ms** para Up/Drop e **2319 / 48,31 ms** para afinação ou afinação + Up + Drop. O caminho em repouso volta a dry após o fade; vozes parciais continuam alinhadas. São referências de software, não latência física de ida/volta.

No sinal gaussiano sintético de 440 Hz, medindo o pico RMS em janela de 256 amostras, o atraso do ataque mudou de **34,15→27,75 ms** (Up), **62,92→48,88 ms** (afinação) e **150,77→48,88 ms** (três pitches). O acorde sintético E2/A2/C#3 → D2/G2/B2 fica dentro de aproximadamente 1 cent nesse teste. Isso não equivale à qualidade perceptual de uma guitarra real, nem permite afinar cordas separadamente em uma entrada mono.

**Perfil offline final:** mesmo NAM/IR, 48 kHz/128 frames, aquecimento de 1000 blocos e 3750 blocos medidos por cenário. AMP/CAB: média 0,5735 ms; Up 0,6470; Drop 0,6611; afinação 0,7564; três pitches 0,7596; todos os efeitos 0,7699 ms (28,9% do orçamento). Todos os efeitos com mixes parciais: média **1,0566 ms**, p99 **2,2399 ms**, máximo **2,9229 ms**, 39,6% do orçamento médio. Zero bytes gerenciados alocados no laço medido. Buffers/planos nativos são pré-alocados por implementação; não foi medida a heap nativa. Uma afinação isolada pode custar mais CPU que na 0.12; o ganho principal é na entrega e no atraso compartilhado. Dados em `v0.13-pitch-performance.txt` e `v0.13-pitch-cost.csv`.

**Interface:** teste WPF final aprovado em 1920×1040, 960×1040, 683×728 e 560×728, com perfis isolados. Os 50 knobs, teclas/LEDs independentes, menus, presets, redimensionamento e acesso por rolagem foram preservados. O mostrador inclui fila wet pronta e buffering compartilhado, sem somar três janelas. Logs `v0.13-ui-*.txt`.

**Dependências e conteúdo:** NAM ABI 2 preservada; SHA-256 de `GuitarDsp.Native.dll`: `D46229152E951E8458A5F61DF1338ADC6628074BE8048CBA2E07C87947213A38`. A DLL adicional `GuitarDsp.Pitch.dll` tem ABI própria 1 e depende somente de KERNEL32/msvcrt no build distribuído. O DSP de pitch é próprio MIT; a FFT usa Signalsmith Linear 0.6.6 MIT, revisão `7bb1c8f36794d6980080ce817c91f8da8fe56a66`, com fontes e licença incluídos. Signalsmith Stretch e SoundTouch foram avaliados, mas não foram incorporados. Pack inalterado: **35 NAMs, 34 IRs e 35 presets**, com licenças e procedência preservadas.

**Limites:** nenhum teste físico de ida/volta, audição de guitarra ou sessão no navegador BandLab foi realizado. A coexistência foi exercitada com clientes WASAPI adicionais, não com a cadeia completa do navegador. A combinação de taxas diferentes foi validada em simulação/regressão; o ensaio de hardware final foi 48→48 kHz. A ausência de esvaziamentos nesses ensaios não garante ausência de cortes em toda configuração. Comece com reserva de 10 ms; se necessário, use 20 ms e acompanhe os contadores. Os resultados 0.12 abaixo são históricos e não descrevem a entrega corrigida da 0.13.

---

# Validação 0.12 — Pitch Drop, afinação digital e mostrador

Data: **15 de dezembro de 2026**. Pitch Drop independente (−24 a 0 st), gestos locais/LED e preferências de tecla migradas sem conflito. Afinação digital uniforme por catálogo de intervalos de cada corda, sem alegar separação de cordas na entrada mono. E padrão → Drop D/C é rejeitado; Drop D → Drop C e E → C/D padrão são suportados. Presets antigos continuam com os novos módulos desligados. O indicador fixo conta módulos habilitados (até 14), tempo recente/pico de DSP, janelas de pitch efetivamente misturadas e ocupação instantânea das filas. A saída esvaziada produz alerta visível.

**83 testes de software aprovados, 0 falhas**, build Release com 0 avisos/erros. **Verificações de software:** regressão, espectro de notas graves em 44,1/48 kHz, persistência/migração, teclas transitórias excluídas, comandos Up/Drop simultâneos, retorno/bypass, contagem de módulos e telemetria. O teste de acorde usa E2/A2/C#3 simultâneos → D2/G2/B2: erros inferiores a 0,4 cent nesse sinal sintético. Com blocos de 73 ou 128 amostras, a saída é idêntica. Isso não representa precisão garantida com guitarra real. Os ensaios de memória incluem mudanças de afinação durante o processamento, sem alocação no trabalhador de áudio após o aquecimento.

A afinação contínua usa FFT **4096/hop 512** para separar melhor notas próximas. Up e Drop mantêm **2048/256**. A versão exploratória de 2048 para afinação contínua deslocava o pico de uma nota do acorde em cerca de 51 cents; foi substituída pela janela maior. A janela equivale a 85,33 ms em 48 kHz para afinação, ou 42,67 ms para cada pitch criativo. Com os três misturando wet, a soma de referência é 170,67 ms. São referências do algoritmo, **não medição de latência física**. Com pitch em repouso e após retornar/crossfade, o caminho dry não é atrasado por essa janela.

**Perfil sintético:** Marshall JCM2000 crunch + Jester Brutal Blend 6, 48 kHz, blocos de 128, 1000 blocos de aquecimento e 3750 medidos por cenário. AMP/CAB: 0,5639 ms médios; Drop: 0,6426 ms; afinação contínua: 0,6461 ms; três pitches: 0,7911 ms; todos os efeitos: 0,8073 ms (30,3% do orçamento), p99 1,5559 ms e máximo 1,6948 ms. Zero bytes alocados no laço medido. Não inclui I/O, resampling ou garantia de ausência de cortes. Dados: v0.12-pitch-performance.txt e v0.12-pitch-cost.csv.

**Interface WPF:** 1920×1040, 960×1040, 683×728 e 560×728; 50 knobs sem escala, controles preservados após resize, rolagem até presets/CAB, três teclas/LEDs independentes, compatibilidade dos destinos e mostrador com valores simulados conferidos. Perfis de teste isolados, sem alterar os dados pessoais. O cabeçalho permanece fixo; os novos cartões podem exigir rolagem em tela cheia. O enquadramento da captura de teste foi corrigido para não recortar a margem do elemento raiz; isso não altera o layout normal.

**Ensaio USB — limitação de estabilidade:** entrada/saída USB 3 em 48 kHz, período real 480 frames e capacidade 1056; reserva de entrada 10 ms. Teste com saída muda, sem salvar áudio, afinador ativo e segunda captura/reprodução WASAPI compartilhada no mesmo processo. O caso de referência sem pitches e sem pedais novos completou os três pedidos (mínimo/128/padrão, 10 s cada) sem esvaziar a saída. Nos perfis finais com os novos módulos, os testes estritos de estabilidade **falharam**: afinação + AMP/CAB registrou 2 esvaziamentos, Drop + AMP/CAB registrou 1, cadeia completa com os três pitches registrou 26, todos no primeiro pedido de 10 s. As filas de captura não tiveram underflow nem descarte; houve uma descontinuidade reportada por abertura. Não houve erro fatal do motor. Isso demonstra entrega de áudio e telemetria, **não valida ausência de cortes**. O modo completo não é recomendado como configuração de baixa latência nesta máquina. Não houve audição de guitarra, BandLab no navegador ou medição física ida/volta.

A tentativa de reduzir o intervalo máximo de consulta de 5 para 2 ms apresentou 19 esvaziamentos em 10 s e foi **revertida**. O agendamento, filas e limites do driver originais foram mantidos. Os logs exploratórios anteriores à janela de 4096 foram preservados; o estado final está nos arquivos v0.12-audio-final-tuning/drop/all.txt. O indicador alerta esvaziamentos da saída, mas não os elimina. Valores médios de DSP offline não permitem concluir que uma configuração será estável sob I/O real.

DLL nativa ABI 2, resampling, planos de filas e conteúdo do pack permanecem iguais: **35 NAMs, 34 IRs e 35 presets**, com suas licenças e hashes. Não há novo formato proprietário nem nova dependência. O trabalho permanece local até o usuário pedir publicação.

---

# Validação da versão 0.11 — Categorias e expansão da biblioteca

Data: **13 de dezembro de 2026**. Os menus AMP, IR e presets exibem a indicação de uso junto ao nome. Clean, Overdrive/Crunch, Distorção, Fuzz e combinações são curadoria editorial, sem alegação de detecção automática ou audição com hardware. IRs usam “Sug.” e uma explicação de que são filtros lineares. Arquivos desconhecidos não são classificados por palavras no nome. Aliases conhecidos exigem correspondência real do SHA-256. Os nomes, referências e JSON dos presets pessoais permanecem iguais; a apresentação usa PresetOption e não modifica o preset persistido.

**76 testes aprovados, 0 falhas**, build Release sem avisos/erros. Além dos 72 anteriores: cobertura de etiquetas/referências e independência do IR na categoria do preset; imports desconhecidos e aliases com hash real/forjado; atualização Vol.1→Vol.2 com colisões pessoais e exclusões; compatibilidade de manifesto antigo e rejeição atômica de categorias/coleções inválidas. Os 69 arquivos foram verificados por SHA-256, abertos no motor nativo e processados em blocos parciais, com saída finita/não nula. Os 35 presets foram executados com defaults neutros e conferidos após salvar/reabrir. A coleção antiga conserva seu ID e seus 25 presets; a segunda instala dez novos uma única vez.

**Biblioteca:** 35 NAMs, 34 WAVs e 35 presets. São 10 NAMs comunitários GPL-3.0 adicionais e 10 variações Jester CC0 adicionais. Os downloads foram conferidos com blobs Git das revisões fixadas e seus SHA-256 estão no manifesto/receita. Os 49 NAM/WAV anteriores permanecem com os mesmos hashes. Textos de licença e procedência estão incluídos; nenhuma captura profissional/comercial restrita foi adicionada. Os novos modelos não declaram taxa de treino: o teste a 48 kHz não transforma essa taxa em taxa de treino conhecida.

O perfil sintético executou os **35 modelos** com IR Emerald Patch 1 em 48 kHz/128 frames, 100 blocos de aquecimento + 300 medidos por modelo. Nos dez novos, média de **0,5354–0,7555 ms/bloco**, cerca de **20,1–28,3%** do orçamento; maior bloco **1,6267 ms** nesse grupo. São custos de DSP offline, sem I/O/conversão de taxa ou garantia de ausência de cortes. Logs/CSV em `validation/v0.11-model-profile.txt` e `v0.11-model-cost.csv`.

Smoke WPF real aprovado em **1920×1040, 960×1040, 683×728 e 560×728**, com perfis isolados e sem iniciar áudio. Verifica presença das indicações nos três menus, salvar/carregar/excluir pela apresentação nova, persistência do Tone, teclas/LEDs independentes, 46 knobs e reflow/rolagem/resize sem sobreposição. Capturas do app foram inspecionadas em tela larga e meia tela; as indicações continuam visíveis no começo dos nomes. Logs `validation/v0.11-ui-*.txt`. Build e regressão em `v0.11-build.txt` e `v0.11-tests.txt`; testes específicos da biblioteca em `v0.11-library.txt`.

Não foram alterados os fontes de captura/reprodução, DSP, resampler ou a DLL nativa ABI 2 desta revisão. As otimizações de filas da 0.10.1 são mantidas. Não foi repetido o ensaio físico WASAPI, não houve nova medição de latência nem audição de guitarra; a validação dos modelos é funcional/sintética. A categoria não garante o resultado com qualquer entrada/Gain. Guia e fontes em TONES.md; reconstrução por `tools/Expand-ToneLibrary.ps1` e receita `tools/factory-expansion-v2.json`.

---

# Validação da versão 0.10.1 — Filas e estabilidade de áudio

Data: **13 de dezembro de 2026**. A fila de entrada troca a margem fixa de dois blocos + 128 frames por um bloco + 64 amostras convertidas; a reserva selecionada é preservada. A saída recebe pacotes de até um bloco DSP convertido, com preenchimento limitado por alvo, proteção monotônica e observação de esvaziamento antes e durante o DSP. No USB disponível, o alvo de saída conserva a capacidade de 1056 frames: alvos menores falharam nos ensaios exploratórios com picos de processamento. Não se afirma redução da fila de saída nesse dispositivo.

**72 testes sem hardware aprovados, 0 falhas**, compilação Release sem avisos/erros. Seis grupos novos cobrem planos/reservas/capacidade; previsão de consumo FIR/phase/drift em 8–192 kHz e blocos parciais; espera sem consumir zeros nem avançar o relógio; invariância de áudio/controle ao dividir uma reposição em pequenos pacotes; crescimento limitado da proteção/zero alocação; comparação de impulso/jitter com uma cópia congelada do pipeline de v0.10.0 (`c907620`, somente classe renomeada). O teste longo usa agora os alvos menores: seis combinações 44,1↔48 e 48↔48 kHz, ±1000 ppm, **180 segundos simulados cada**, zero faltas/descartes e convergência para o drift imposto.

O controle PI tem anti-windup, suavização e limite de ±0,2%, atualizado uma vez por reposição. A cadeia temporária de aquecimento é muda e descartada antes de iniciar os fluxos; a cadeia real começa nova. `TieredCompilationQuickJitForLoops=false` é aplicado igualmente ao app e aos testes. A thread solicita MMCSS Pro Audio/HIGH, informa o resultado real e devolve a associação ao parar. DSP dos pedais/NAM/IR, DLL nativa ABI 2, arquivos do pack, taxa de treino e ordem da cadeia não foram alterados.

Comparação de filas por impulso, **simulação sem custo de CPU/driver real**. Inclui pacotes, blocos, FIR, fase de captura, espera e relógios; não é latência física nem promessa de ganho em toda configuração:

| Entrada → saída | Reserva | Drift | Atraso extra de captura | Impulso anterior / novo | Diferença |
|---|---:|---:|---:|---:|---:|
| 48 → 48 kHz | 0 ms | 0 ppm | 0 ms | 30,771 / 26,583 ms | −4,188 ms |
| 48 → 48 kHz | 10 ms | 0 ppm | 10 ms | 51,104 / 46,583 ms | −4,521 ms |
| 48 → 48 kHz | 20 ms | 0 ppm | 20 ms | 61,292 / 56,583 ms | −4,708 ms |
| 44,1 → 48 kHz | 10 ms | +1000 ppm | 10 ms | 48,938 / 39,125 ms | −9,812 ms |
| 48 → 44,1 kHz | 20 ms | −1000 ppm | 20 ms | 53,515 / 55,011 ms | +1,497 ms |

Todos os cinco cenários novos tiveram zero faltas de entrada/saída e descartes. No último, o PI restaura margem que o controle proporcional anterior perdia com entrada lenta; por isso houve aumento de 1,497 ms, em vez de redução. CSV em `validation/v0.10.1-queue-simulation.csv`. O teste impõe redução nos casos com relógios iguais e continuidade/limite de fila nos casos com drift, sem ocultar esse custo de proteção.

**USB físico, saída muda, 9 sessões de 10 segundos**: reservas 0/10/20 ms × pedidos mínimo/128/padrão. Captura e reprodução NAudio compartilhadas adicionais simultâneas receberam dados; não foram salvos arquivos de áudio. Marshall JCM2000, IR Brutal Blend 6, gain +33 dB e todos os pedais do cenário ativos, incluindo pitch/wah acionados. O ensaio de pedido 128 usa somente consulta periódica para exercitar fallback de eventos. Entrada/saída reais **48 kHz**, período **480 frames**, capacidade **1056**, IAudioClient3 sem fallback; MMCSS Pro Audio/HIGH aceito. Em todas as nove: **0 faltas, 0 descartes, 0 esvaziamentos observados após priming**, GC delta 0/0/0. O driver reportou **1 descontinuidade por sessão**, registrada sem suprimi-la. Maior bloco DSP observado até **6,059 ms**, pacote até **6,291 ms** e intervalo de atendimento até **16,612 ms**; as médias não garantem deadlines. Logs separados em `validation/v0.10.1-usb-reserve{0,10,20}.txt`.

Benchmark sintético offline, Marshall + mesmo IR + todos os efeitos, 48 kHz / 128 frames, 10 s após aquecimento: média **0,6756 ms**, p99 **1,1849 ms**, máximo **2,4665 ms**, carga DSP **25,3%**, **0 bytes** alocados no loop medido. É custo de processamento, não CPU total ou atraso de monitor. CSV/log em `v0.10.1-pedal-cost.csv` e `v0.10.1-performance.txt`.

Smoke WPF aprovado em 1920×1040, 960×1040, 683×728 e 560×728, com perfis isolados e sem áudio. Preserva os 46 knobs, organização/reflow, rolagem, presets, overlays e teclas/LEDs independentes de pitch/wah; logs `v0.10.1-ui-*.txt`. Build/testes em `v0.10.1-build.txt` e `v0.10.1-tests.txt`. Guia operacional e referências reais de APIs em AUDIO-GATE.md.

**Limites:** não foi feita audição com guitarra ou medição física de ida/volta, nem teste de uma sessão real do BandLab no navegador. O segundo cliente verifica compartilhamento WASAPI, mas não equivale ao BandLab. Não houve teste físico da entrada Tank-G de 44,1 kHz, que não está disponível nesta configuração. Picos maiores que a margem/capacidade, processamento sustentado excessivo ou descontinuidade do driver ainda podem interromper áudio. A janela de 2048 amostras do pitch ativo permanece igual. Nenhuma preferência pessoal foi redefinida; testes de UI/biblioteca usaram pastas isoladas.

---

# Validação da versão 0.10 — Wah por tecla independente

Data: **13 de dezembro de 2026**. WAH · CLASSIC adicionado depois de Pitch e antes de Filter Lab/AMP. Filtro próprio: bandpass TPT ressonante, varredura logarítmica HEEL→TOE, subida/retorno e Mix com transição de 5 ms. Não é simulação de componentes do Cry Baby nem comparação perceptual com hardware. Sem nova dependência ou alteração da DLL/ABI 2, modelos ou IRs.

**66 testes sem hardware aprovados, 0 falhas**, build Release sem avisos/erros: 58 anteriores e oito grupos de wah. Cobrem limites; migração de estado/presets e teclas; pitch=W antigo preservado com wah em F2; rejeição de teclas iguais; comandos ausentes do JSON; bypass/repouso/Mix 0 exatos; retorno ao dry; posição por amostras; varredura logarítmica; resposta estacionária contra fórmula independente de bandpass bilinear em 44,1/48/96 kHz, Q 1,5/6 e sinais de 200/800/2200/4000 Hz; blocos parciais; extremos/trocas ao vivo em 8/44,1/48/96 kHz; rejeição de DC/silêncio e zero alocação após aquecimento.

Posição antes da distorção comparada a um wah externo seguido por outra cadeia com AMP não linear. As quatro combinações pitch/wah acionados/desacionados produziram resultados distintos e finitos. Presets antigos ficam com wah desligado. Sinal raw do afinador/gate preservado.

Smoke WPF em perfis isolados, sem abrir áudio: Espaço+W simultâneos; liberação independente; repetição; Alternar; mouse/perda de captura; perda de foco, editor/modificadores, bypass, mudança de tecla e StopMonitor; LEDs; seletores sem conflito; seis parâmetros persistidos sem restaurar latch; preferências separadas e migração de pitch=W. Layout com 46 knobs, sem cortes/sobreposição, mesmas instâncias/valores após resize, overlays e rolagem aprovados.

| Janela externa | Área útil | Board / rolagem |
|---|---:|---|
| 1920×1040 | 1880×977 DIP | 1860×902, sem rolagem |
| 960×1040 | 920×977 DIP | 903×1444, rolagem vertical |
| 683×728 | 643×665 DIP | 626×2014, rolagem vertical |
| 560×728 | 520×665 DIP | 503×2595, rolagem vertical |

Benchmark sintético: Marshall JCM2000 + IR Brutal Blend 6 + pitch/wah acionados + todos os outros efeitos. DSP 48 kHz, blocos de 128, 10 s após aquecimento: média **0,6871 ms**, p99 **1,3230 ms**, máximo **3,1248 ms**, carga de processamento **25,8%**, **0 bytes** alocados no loop. O máximo excedeu o orçamento de 2,667 ms/bloco; médias/p99 não garantem deadlines em Windows. Comparação sem novos efeitos com referências anteriores aprovada. CSV em validation/v0.10-pedal-cost.csv e log em v0.10-performance.txt. São tempos de processamento, não latência física total ou CPU inteira.

Build em validation/v0.10-build.txt; UI em validation/v0.10-ui-*.txt. Nenhum áudio pessoal salvo. Não houve audição com guitarra/Cry Baby real, novo ensaio WASAPI em hardware ou medição de ida/volta. O wah não adiciona FFT/lookahead/buffer de atraso, mas altera fase; não se afirma latência física zero ou equivalência sonora comercial. Guia/referências em WAH.md.

---

# Validação da versão 0.9 — Reorganização por largura

Data: **13 de dezembro de 2026**. O Viewbox foi removido. Um painel WPF próprio distribui os cartões em linhas conforme a largura disponível; bancos de knobs quebram de linha e não são reduzidos por escala. Mais espaçamento: 12 DIP entre cartões de uma linha, margem de 6 DIP nas laterais de cada knob e cartões com padding de 8 DIP. Os knobs medem 76×96 DIP em todos os tamanhos testados. Áudio, cabeçalho do AMP, caixa, presets e painéis de afinador/diagnóstico também se reorganizam. Cabeçalho com Iniciar/Parar fica fixo. Em janelas pequenas há rolagem vertical; não horizontal.

**58 testes sem hardware aprovados, 0 falhas**; build Release sem avisos/erros. Smoke WPF real em perfis isolados, sem abrir áudio, com capturas visuais inspecionadas. Foram mantidos os cenários anteriores de biblioteca, presets, afinador, pitch/LED, bypass e UI Automation dos oito knobs de ambiência.

| Janela externa do ensaio | Área útil medida | Largura do board | Altura do conteúdo |
|---|---:|---:|---:|
| 1920×1040 | 1880×977 DIP | 1860 DIP | 902 DIP, sem rolagem |
| 960×1040 | 920×977 DIP | 903 DIP | 1252 DIP, rolagem vertical |
| 683×728 | 643×665 DIP | 626 DIP | 1822 DIP, rolagem vertical |
| 560×728 | 520×665 DIP | 503 DIP | 2303 DIP, rolagem vertical |

Verificações: os 40 knobs mantêm 76×96 DIP; nenhum está fora da largura do conteúdo ou do próprio banco; cartões não se sobrepõem; scroll horizontal inexistente; caixa e último preset acessíveis no fim da rolagem; botão de monitor dentro do cabeçalho fixo; ordem dos grupos preservada até CAB final. Resize em tempo real atravessa modos largo/estreito e restaura a janela original, comprovando mesma identidade dos controles e igualdade do Tone antes/depois. Nada é destruído/recriado para trocar de layout.

Roda do mouse: sobre knob sem foco, o gesto chega ao ScrollViewer, avança a rolagem quando necessária e mantém o Tone igual. Após foco por clique, a roda ajusta o valor como antes. Teclado/setas/reset continuam aprovados. Painéis de afinador e diagnóstico têm limites ajustados, campos responsivos e rolagem própria; exclusão mútua e Esc verificados também nas janelas menores.

Logs em validation/v0.9-ui-*.txt e build em validation/v0.9-build.txt. A captura do fim da janela 683×728 mostra caixa/presets alcançáveis enquanto o cabeçalho permanece visível. Os ensaios usam dimensões lógicas WPF do ambiente; não verificam fisicamente todos os monitores e configurações de DPI.

Nenhum fonte do motor DSP, arquivo NAM/IR ou formato de preset foi modificado. Nova classe ResponsivePanel é implementação própria MIT, sem dependências adicionais. Não foi feito novo teste de áudio em hardware, audição com BandLab ou medição de latência nesta versão de interface. Pacote e licenças anteriores preservados. Guia em LAYOUT.md.

---

# Validação da versão 0.8.1 — LED do pitch

Data: **13 de dezembro de 2026**. Indicador circular vermelho de 12 DIP no cabeçalho do pitch, com brilho enquanto o comando está acionado e aparência escurecida em repouso. Acende por tecla ou mouse; no modo Alternar permanece aceso até o próximo toque. Segue a liberação já existente ao desativar janela, desligar o pitch, mudar tecla/modo, parar monitor ou carregar preset. Indica o comando de acionamento, não medição do processamento ou conclusão da rampa Retorno.

Build Release aprovado, 0 avisos/erros. Smoke WPF em perfil isolado aprovado, reutilizando os cenários reais de teclado/mouse/alternância e verificando o estado do LED junto com o comando, incluindo repetição, perda de captura, janela, bypass e carregamento de timbre. Testes de layout, acessibilidade dos oito knobs de ambiência, persistência, overlays e redimensionamento continuam aprovados em janela externa 1366×728, área útil 1334×673 DIP. Relatório em validation/v0.8.1-ui.txt.

Mudança apenas visual; motor DSP, formato de presets, modelos e IRs inalterados. A suíte de áudio completa de 58 testes foi executada na 0.8, descrita abaixo; não foi repetida para esta alteração de indicador. Não houve abertura de áudio ou ensaio de latência na 0.8.1.

---

# Validação da versão 0.8 — Pedalboard compacto

Data: **13 de dezembro de 2026**. Alteração de interface WPF: 40 potenciômetros menores, grupos próximos, compressor/pitch/filtro lado a lado, AMP e gate na segunda linha, phaser/tremolo/chorus/delay/reverb na terceira e CAB no final. Chorus, delay e reverb usam oito novos controles AmpKnob com as mesmas faixas, valores padrão e parâmetros anteriores. Nenhum arquivo DSP, modelo, IR ou formato de preset foi alterado nesta entrega; a ABI nativa continua 2.

**58 testes sem hardware aprovados, 0 falhas**, build Release com 0 avisos/erros. Smoke WPF real em três perfis isolados, sem iniciar monitor, com os testes anteriores de modelos/presets/knobs/afinador/pitch e novos testes de apresentação, acessibilidade e persistência dos controles de ambiência. Capturas inspecionadas visualmente.

| Janela externa usada no ensaio | Área útil medida em DIP | Escala do board | Resultado |
|---|---:|---:|---|
| 1920×1040 | 1888×985 | 1,180 | 40 knobs, todos os painéis e rodapé dentro da janela |
| 1366×728 | 1334×673 | 0,915 | Mesmos controles sem rolagem |
| 1100×620 | 1068×565 | 0,768 | Ajuste para janela menor, sem cortes nos controles |

As duas primeiras dimensões externas deixam margem para a barra de tarefas em telas de 1920×1080 e 1366×768. Isso não equivale a teste físico de todos os monitores/escalas de DPI. O Viewbox ajusta a interface vetorial ao espaço disponível; textos/controles ficam menores em áreas menores. Logs: validation/v0.8-ui-1920-1040.txt, v0.8-ui-1366-728.txt e v0.8-ui-1100-620.txt. Perfil separado impede sobrescrever a biblioteca/presets reais.

Verificados: 40 controles visíveis, ausência de sliders no board, limites dos cartões/knobs e bancos; oito novos knobs ajustados via UI Automation e persistidos no timbre; leitura de fração de ms no chorus; teclado/roda/reset e controles indisponíveis do amp; ordem de leitura por linhas e CAB final; atalho local do pitch com Espaço/tecla configurada; repetição, liberação e mouse; afinador/mute temporário; diagnóstico sobreposto e exclusão mútua com afinador; limites dos painéis sobrepostos e fechamento por Esc. Atualização automática da geometria ao redimensionar a janela. A interface normal abre maximizada.

Não houve novo ensaio de áudio/hardware ou medição de latência nesta mudança de layout. O motor de áudio é o da 0.7.1; resultados anteriores abaixo conservam suas datas/configurações. Biblioteca 25 NAMs/24 IRs/25 presets e licenças preservadas. Build em validation/v0.8-build.txt. Guia de uso: LAYOUT.md.

---

# Validação da versão 0.7.1 — Caixa fixa no final

Data: **13 de dezembro de 2026**. A cadeia agora é fixa: Compressor → Pitch → Filter Lab → Gain/AMP/EQ/Volume → Gate → Phaser → Tremolo → Chorus → Delay → Reverb → CAB → Master/limite. Interface e processamento usam a mesma ordem; o cartão do gate também foi alinhado à sua posição após o AMP. O seletor de posição da caixa e a opção correspondente no motor foram removidos.

**58 testes sem hardware aprovados, 0 falhas**, build Release sem avisos/erros. O teste de convolução foi ampliado: tremolo estéreo, chorus, delay e reverb são processados primeiro; a saída com IR estéreo é comparada a uma convolução independente calculada por canal. Também alterna CAB bypass, comprovando que os estados permanecem aquecidos e os canais não são somados. Um preset JSON antigo com CabAfterEffects=false é aceito, mantém os outros efeitos e não recupera a ordem anterior; o campo obsoleto deixa de ser salvo. Presets sem esse campo também seguem o único caminho do motor.

Smoke WPF aprovado em perfil isolado, com teste da ordem dos cartões Gate → Modulação → Ambiência → CAB, ausência do seletor antigo, preservação do bloqueio de troca do arquivo IR durante o monitor e regressões de teclado/pitch/afinador/presets. Captura de tela inspecionada: caixa visível após o reverb.

Ensaio sintético com Marshall JCM2000 + IR Brutal Blend 6 + todos os efeitos, DSP 48 kHz, blocos de 128: média **0,6666 ms**, p99 **1,1425 ms**, máximo observado **1,5212 ms**, carga de processamento **25,0%**, **0 bytes** de alocação gerenciada após aquecimento. Não é medição de latência nem garantia de deadlines em Windows. Dados em validation/v0.7.1-pedal-cost.csv e v0.7.1-pedals.txt; build em v0.7.1-build.txt e UI em v0.7.1-ui-smoke.txt.

O ensaio USB mudo anterior da 0.7 já exercitou esse caminho de convolução final. **Não foi repetido hardware nem realizada audição com guitarra/BandLab nesta correção.** Resultados anteriores abaixo conservam suas próprias configurações e não descrevem a ordem atual. A ordem fixa pode alterar o timbre de presets antigos que usavam CAB antes das modulações. Motor NAM, dados, licenças e ABI nativa 2 permanecem iguais.

---

# Validação da versão 0.7 — Pedal Lab

Data: **13 de dezembro de 2026**. Novos pedais próprios MIT; motor nativo ABI 2 e arquivos do TonePack Vol.1 sem alteração. Esta seção descreve somente os ensaios da 0.7; resultados anteriores abaixo têm suas respectivas datas e configurações.

## DSP e persistência

**58 testes sem hardware aprovados, 0 falhas** (47 anteriores + 11 grupos novos); build Release sem avisos/erros. Os grupos novos cobrem: migração de configurações antigas com efeitos desligados; presets com todos os parâmetros novos e preferência de tecla separada; rejeição de valores inválidos; gesto transitório ausente do estado salvo; bypass exato; subida/retorno; processamento em blocos parciais; compressor contra razão estática calculada; filtros/synth com parâmetros extremos, silêncio e troca de modo; envelope por dinâmica; phaser e tremolo estéreo; IR após efeitos contra convolução de referência por canal; bloqueio de mudança de ordem durante sessão; **zero bytes de alocação gerenciada** no processamento após aquecimento.

Pitch: sinais senoidais **sintéticos** de 82,4069 e 440 Hz, em 44,1 e 48 kHz, com intervalos −12, −5, +7 e +12 st. As frequências espectrais dominantes ficaram dentro da tolerância de 25 cents de seus alvos; os valores observados ficaram aproximadamente entre 41,19 e 879,99 Hz. Também foram exercitadas mudanças de ±24 st e acionamento/retorno em 44,1/48/96 kHz. Isso valida o algoritmo em sinais simples, não qualidade em acordes ou afinação garantida de guitarra real.

Filtro: oito modos distintos, funcionamento em 44,1/48/96 kHz, silêncio de 1,5 s após o estímulo e parâmetros nos extremos sem saída não finita. O Mono synth é rastreador monofônico simples. Nenhum desses ensaios mede fidelidade à FM4 ou ao Whammy comercial.

O pitch usa janela de análise de 2048 amostras, ~42,7 ms em DSP 48 kHz; é uma característica do projeto, **não latência física medida**. Ataques e acordes podem apresentar difusão/metalicidade. Bypass/repouso voltam ao caminho direto; retorno tem crossfade de até 12 ms após alcançar zero.

## Interface

Smoke WPF real em perfil isolado, sem abrir monitor: validação anterior do TonePack/amp/afinador e novos testes de Espaço, repetição de tecla, liberação em editor e ao desativar janela, bloqueio em segundo plano/com modificador, tecla F8, alternância, captura de mouse, desligamento do efeito, round-trip de presets e bloqueio do seletor de ordem enquanto há sessão. Espaço em Preview é consumido antes do botão Iniciar/Parar em foco. A captura de tela é uma prévia sem áudio real. Nenhum atalho global foi registrado.

## Desempenho sintético neste computador

Marshall JCM2000 crunch + IR Brutal Blend 6, pitch +12 acionado, Filter Lab Vowel, compressor, phaser, tremolo, chorus, delay e reverb ligados. DSP 48 kHz, blocos de 128, 10 segundos sintéticos por cenário após aquecimento. Tempos de parede por bloco, sujeitos ao escalonador; o orçamento de áudio por bloco é 2,667 ms. Não incluem I/O e conversão de taxa, não são porcentagem da CPU inteira nem latência.

| Ordem | Média | p99 | Máximo observado | Carga DSP | Alocações |
|---|---:|---:|---:|---:|---:|
| CAB antes dos efeitos | 0,6148 ms | 1,0838 ms | 1,4311 ms | 23,1% | 0 bytes |
| CAB depois dos efeitos | 0,7533 ms | 1,5506 ms | 51,0666 ms | 28,2% | 0 bytes |

O máximo de 51 ms inclui uma pausa observada no processo e excede o orçamento; não se afirma ausência de cortes em qualquer carga. Média/p99 não garantem deadlines em Windows. O CAB final usa dois estados de convolução e custa mais. Dados: `validation/v0.7-pedal-cost.csv`. A regressão sem os novos pedais também passou na comparação com as referências sintéticas anteriores: drive+IR idêntico, diferença máxima ~1,6894e−6 para Marshall+IR em relação à DLL antiga usada na referência. Não se trata de nova mudança no motor NAM nesta versão.

## WASAPI compartilhado com segundo cliente, saída muda

Dispositivo **3- USB Audio Device**, entrada mono 48 kHz, saída estéreo 48 kHz, canal 1, reserva 20 ms. Tank-G USB em 44,1 kHz **não estava disponível neste ensaio**. Marshall JCM2000 + IR Brutal Blend 6 e todos os efeitos novos e anteriores ligados, pitch acionado, afinador dry em paralelo; gate bypass. Outro cliente NAudio compartilhou a mesma captura e reproduziu zeros simultaneamente. Nenhuma gravação foi salva; saída do GuitarDSP também muda.

Três sessões de **10 s**, pedidos 0 / 128 / −1. Driver aceitou **480 frames**, buffer **1056 frames**, IAudioClient3, sem fallback. Sessão 128 deliberadamente sem eventos para testar recuperação por consulta periódica. Última sessão com CAB depois dos efeitos, demais com CAB antes. Mudança de ordem via SetControls foi rejeitada antes de chegar à thread de áudio.

| Pedido | Faltas | Descartes | Descontinuidades reportadas | Carga DSP | Maior bloco |
|---|---:|---:|---:|---:|---:|
| 0 | 0 | 0 | 3 | 35,5% | 10,922 ms |
| 128 (sem eventos) | 0 | 0 | 3 | 22,0% | 2,608 ms |
| −1 / CAB no final | 0 | 0 | 1 | 36,8% | 6,158 ms |

Logs completos em `validation/v0.7-audio-usb.txt`. É um teste curto e mudo de concorrência WASAPI, **não uma audição com guitarra, teste do navegador BandLab real, teste de todos os dispositivos nem medição de latência entre entrada e saída**. Houve descontinuidades sinalizadas pelo driver; zero faltas/descartes do app não elimina esse dado. Os testes anteriores de conversão 44,1↔48 kHz e relógios independentes continuam na suíte.

## Limites da entrega

Sem validação perceptual com guitarra, gravação de comparação, controle MIDI/USB da pedaleira, importação de patches FM4, preservação de formantes ou identidade com algoritmos comerciais. Não foram alterados drivers, formatos de dispositivos ou firmware. Novos efeitos e CAB final aumentam custo/atraso; compare um de cada vez com volume baixo. A biblioteca 25 NAMs / 24 IRs e suas licenças permanecem incluídas, sem novos arquivos de terceiros nesta versão.

---

# Validação da versão 0.6 — TonePack Vol.1

Data: **12 de dezembro de 2026**. **47 testes sem hardware aprovados, 0 falhas**; build Release com 0 avisos e 0 erros. Smoke WPF real aprovado em perfil isolado. Logs: `validation/v0.6-build.txt`, `v0.6-pack-tests.txt`, `v0.6-ui-smoke.txt`, `v0.6-profile.txt` e `v0.6-model-cost.csv`.

## Conteúdo e integridade

* **25 NAMs e 24 IRs**, todos com hashes únicos. Oito arquivos da seleção anterior preservados. Vinte NAMs comunitários GPL-3.0, onze IRs Jester CC0, seis MATCHIR BestPlugins GPL-2.0-or-later, cinco NAMs e sete IRs experimentais próprios MIT. Não foram incluídos arquivos T3K ou samplers comerciais sem autorização de redistribuição verificada.
* Cada download novo foi comparado ao SHA-1 do blob Git da revisão fixada; o manifesto também fornece SHA-256. Todos os 49 arquivos carregaram no NAM Core incluído e produziram áudio finito e não nulo com estímulo sintético e blocos parciais de 113 amostras.
* Os vinte NAMs antigos não declaram taxa; foram testados em DSP 48 kHz, sem adulterar o arquivo para inventar uma taxa de treino. Os cinco experimentais declaram 48 kHz. Os seis MATCHIR são 44,1 kHz; demais IRs 48 kHz. A adaptação nativa de IR foi exercitada.
* O gerador foi executado novamente com `--pack-root assets/factory`; manifesto e hashes dos resultados permaneceram idênticos. Usa somente biblioteca padrão Python e parâmetros próprios para os experimentos. Não houve gravação nem uso de áudio pessoal.

## Presets, interface e experimentos

Vinte e cinco presets resolvem seus modelos/IRs e processam sem amostras inválidas. Master −24 dB, Gain 0 dB e gate desligado. Testados: instalação idempotente, preservação de último timbre/áudio/preset pessoal, colisões de nomes e exclusão que permanece após reiniciar. Não se substitui o estado pessoal por uma configuração de fábrica.

O smoke WPF verificou 26 escolhas de AMP (25 arquivos + drive), 26 de CAB (24 arquivos + demo + sem IR), 25 presets PACK, round-trip dos controles, aviso de NAM experimental e regressões de afinador/potenciômetros. A imagem salva é prévia sem captura real.

EXP NAM: silêncio pós-prewarm abaixo de 0,00001, saída limitada no ensaio e respostas dinâmicas distintas. Relação RMS entre estímulos de 0,15 e 0,01: aproximadamente 14,48 no Clean e 2,91 no Fuzz. Isso verifica diferenças do algoritmo, não fidelidade a hardware.

EXP IR: respostas de 25 Hz e 18 kHz abaixo de 15% da resposta de 1 kHz no Open Bright; Modern Tight transmite mais energia a 8 kHz que Dark Doom; Stereo Wide tem dois canais. São testes de filtros sintéticos, não de acústica física.

## Custo de processamento

Perfil offline dos 25 modelos, cada um com o mesmo IR Emerald Patch 1, DSP 48 kHz, blocos de 128, preparação de 100 blocos e medição de 300 blocos. Fragmento sintético curto repetido, Gain 0 dB, Master −24 dB, sem gate/efeitos ativos. Cada combinação foi verificada quanto a amostras finitas. Média/p95/máximo/pico estão no CSV.

Neste computador, médias da cadeia ficaram aproximadamente entre **0,16 e 0,77 ms por bloco**: EXP perto de **6%** do tempo de áudio gerado, capturas comunitárias aproximadamente **17–29%**. Exclui conversão de taxa/I/O, varia com escalonamento/carga e não é CPU total ou latência. Não valida tempo real em toda máquina ou todos os ganhos. Não houve comparação auditiva nem julgamento de qualidade profissional.

## Limites

Motor de áudio e DLL nativa não foram alterados em relação à 0.5.1. SHA-256 nativo: `d46229152e951e8458a5f61df1338adc6628074be8048cba2e07c87947213a38`, ABI 2. Esta versão muda biblioteca/presets e identificação das origens. Os ensaios físicos históricos abaixo continuam sendo resultados daquelas versões; **não houve nova sessão física de guitarra/BandLab ou medição de latência na 0.6**.

Os 25 NAMs não representam 25 amplificadores físicos diferentes: há canais/ajustes do mesmo equipamento, duas capturas de modelador digital, uma origem LT não detalhada e cinco experimentos sem hardware. Os 24 IRs não representam 24 caixas capturadas: há variações de microfone/blend, seis correspondências espectrais sem caixa identificada e sete sínteses próprias. Compatibilidade de carga não comprova som fiel, ausência de ruído, equilíbrio de volume ou imunidade a cortes.

O runtime MinGW nativo apresentou limitação em caminhos de biblioteca muito longos, próximos/acima do limite legado de 260 caracteres. Os testes de presets usam um diretório temporário curto, comparável ao AppData padrão. Prefira o perfil de dados padrão e uma pasta de extração curta. Não foi alterado o motor para alegar suporte a caminhos longos.

Meteoro Wector/Nitrous/F-900 e samplers NVA/Komposition101/Forward Audio foram pesquisados e documentados como **links externos para download pessoal**. Seus arquivos não foram obtidos nem testados. Não se afirma compatibilidade de variantes externas A2/futuras sem importação e teste.

Para repetir, na raiz do projeto:

```powershell
.\Build.ps1 -SkipNative
dotnet run --project tests/GuitarDsp.Tests -c Release --no-build -- . --pack-only
dotnet run --project tests/GuitarDsp.Tests -c Release --no-build -- . --pack-profile
# Python 3.10+ e acesso às revisões públicas fixadas:
python tools/Create-TonePack.py
```

Relatórios históricos abaixo descrevem suas respectivas versões e DLLs.

---

# Validação da versão 0.5.1

Data: **12 de dezembro de 2026**. **44 testes sem hardware**, **2 verificações de hardware** (enumeração e coexistência/reinício) e **1 ensaio de desempenho/comparação** aprovados, totalizando 47 verificações distintas, além do smoke WPF. Build Release: 0 avisos, 0 erros. Logs em `validation/v0.5.1-*.txt`. A DLL nativa mudou; modelos, IRs e dependências não mudaram.

## Alterações para reduzir cortes

* Ponte nativa usa `Activation::enable_lut` do NAM Core 0.6.2 com 65537 pontos em −8..8 para Tanh, inicializada antes dos modelos. FTZ/DAZ por thread, restaurado ao sair. **ABI 2**, DLL SHA-256 `d46229152e951e8458a5f61df1338adc6628074be8048cba2e07c87947213a38`. Compilada com o mesmo GCC 16.2/w64devkit 2.12 e baseline SSE2, sem exigir AVX. Fontes NAM/Eigen intactos.
* A cadeia gera áudio antes de adquirir o buffer WASAPI. Consulta periódica limitada a metade do período (1–5 ms), descontando o tempo de processamento antes de esperar novamente. Resolução de timer de 1 ms solicitada somente durante a sessão e devolvida ao parar. O teste intermediário com espera relativa mostrou acúmulo no modo sem eventos; isso motivou a correção do agendamento.
* Reserva adicional do app 0/10/20/40/80 ms, padrão 10. Independe do período do driver e aumenta o atraso. Simulação de atraso de captura de 20 ms: 612 frames faltantes sem reserva extra, **0 com reserva de 20 ms**. Não simula todos os tipos de pausa no processamento/driver.
* Testados: restauração do estado de ponto flutuante, persistência/migração da reserva de áudio, regressões anteriores e UI WPF com mudança/salvamento da reserva. Os testes de FIR, gate, modelos/IRs, afinador e 18 minutos de áudio simulado com deriva continuam aprovados.

## Desempenho e diferença numérica

Sinal **sintético**, sem áudio de usuário: 110 + 330 Hz, cinco segundos por cenário, blocos de 128 em 48 kHz, Gain +12 dB, Master −18 dB e EQ não neutro. Antes e depois da mudança da DLL, neste computador. Máximos incluem interrupções do escalonador; os tempos variam com carga, frequência da CPU e modelo.

| Cenário | Média anterior | Média nova | p99 novo | Maior diferença absoluta do sinal |
|---|---:|---:|---:|---:|
| Drive básico + IR | 0,1770 ms | 0,1761 ms | 0,4717 ms | 0 |
| Marshall JCM2000 | 0,8281 ms | 0,5288 ms | 0,8146 ms | 0,00000082329 |
| Marshall JCM2000 + IR Brutal Blend 6 | 0,8017 ms | 0,5586 ms | 0,9789 ms | 0,0000016894 |

Marshall+IR usou aproximadamente **30% menos tempo médio por bloco** nesse ensaio. Erro RMS relativo de 0,0000011297 nesse cenário. A tabela aproxima Tanh: não é equivalência bit a bit nem avaliação perceptual/validação de todos os NAMs. Comparação usou referências sintéticas geradas localmente com a DLL 0.5, guardadas no diretório ignorado `artifacts/performance-reference`. Em outro checkout, `--perf-only` mede desempenho e só compara se as referências locais existirem; não cria uma referência anterior automaticamente.

## Ensaio USB com o modelo da configuração relatada

Entrada **USB-Audio em 44,1 kHz, canal 2**, saída **USB Audio Device em 48 kHz**, DSP 48 kHz. Marshall JCM2000 + IR Jester Brutal Blend 6, Gain +33 dB, gate desligado, EQ e efeitos ativos, afinador ativo, **saída do app em mudo**. Reserva extra de 20 ms. Segundo cliente capturando a mesma entrada e segundo player reproduzindo zeros, sem salvar áudio. Três reinícios de 30 s, total aproximado de 90 s:

| Pedido | Eventos usados | Faltas | Descartes | Flags de descontinuidade | Maior bloco DSP | DSP médio |
|---|---|---:|---:|---:|---:|---:|
| 0 (mínimo) | Sim | 0 | 0 | 3 | 4,913 ms | 42,0% |
| 128 | Não, para testar polling | 0 | 0 | 1 | 4,021 ms | 25,2% |
| −1 (padrão) | Sim | 0 | 0 | 1 | 5,292 ms | 44,9% |

Períodos reais 441/480 frames (**10 ms** em cada endpoint), buffers reais 970/1056 frames. O pedido de 128 foi limitado pelo driver a 441/480. Correção de relógios final de +215/−5/+78 ppm. Captura/reprodução secundárias funcionaram nos três ciclos. O teste agora falha se o ensaio com modelo pesado registrar frames faltantes ou descartados.

**DSP médio** é tempo de parede na cadeia dividido pela duração do áudio gerado; não é CPU total, não inclui conversão/I/O e não é latência. O ensaio físico com Gain +33 e efeitos ativos tem sinal e condições diferentes do benchmark de senoides; não se deve comparar diretamente seus percentuais.

**Limites:** as flags de descontinuidade do driver continuam existindo. Ausência de faltas/descartes internos não comprova ausência de estalos na saída física. Não houve audição de guitarra, medição de latência total, teste físico de horas ou gravação real no BandLab. O timer não garante prazo no Windows, especialmente com aplicativo minimizado/oculto. A reserva não corrige processamento sustentado insuficiente, clipping ou gate da própria pedaleira. A validação física desta correção cobriu a combinação USB relatada; resultados da direção inversa da 0.5 não foram reatribuídos à 0.5.1.

Para repetir, após compilar, selecionando nomes que existam no computador:

```powershell
$env:GUITARDSP_TEST_INPUT = '2- USB-Audio'
$env:GUITARDSP_TEST_OUTPUT = '3- USB Audio Device'
$env:GUITARDSP_TEST_MODEL = 'Marshall JCM2000 crunch - Tim R.nam'
$env:GUITARDSP_TEST_CHANNEL = '1' # índice zero = canal 2
$env:GUITARDSP_TEST_SECONDS = '30'
dotnet run --project tests/GuitarDsp.Tests -c Release --no-build -- . --audio-only --audio-smoke --devices
# Medição de desempenho; não abre dispositivos:
dotnet run --project tests/GuitarDsp.Tests -c Release --no-build -- . --perf-only
```

Relatórios históricos abaixo descrevem suas respectivas versões e DLLs.

---

# Validação da versão 0.5

Data: **12 de dezembro de 2026**. Build Release com **0 avisos e 0 erros**. **41 testes sem hardware aprovados**, mais enumeração e coexistência WASAPI (**43 verificações distintas**, 0 falhas), além do smoke WPF. Logs: `validation/v0.5-build.txt`, `v0.5-tankg-44100-to-48000.txt`, `v0.5-48000-to-44100.txt`. A DLL NAM, os quatro modelos e os quatro IRs continuam os mesmos da 0.4.

## Interrupção por índice fora do array

O ensaio prolongado da cadeia reproduziu uma `IndexOutOfRangeException` em `StereoEffects.Process` antes da correção. O problema era a soma em float de uma posição negativa fracionária ao tamanho da linha de atraso do chorus. Uma regressão específica usa buffer de 1924 amostras, posição 720 e atraso `720.00006103515625f`: o cálculo anterior produz índice 1924, fora do array. A versão corrigida interpola corretamente e mantém sinal constante. O histórico era atualizado mesmo com chorus desligado, portanto desligar o efeito não evitava o defeito.

Depois da correção, seis simulações de **180 segundos cada** (18 minutos de áudio simulado ao todo) passaram, sem faltas nem descartes: 44,1→48, 48→44,1 e 48→48 kHz, com relógio de entrada −1000 e +1000 ppm. A correção convergiu a aproximadamente ±1000 ppm. Isso não equivale a 18 minutos de teste físico com guitarra.

## Conversão e gate

* Conversão FIR exercitada em 44,1→48, 48→44,1 e 96→48 kHz, com senoides de 82,4 Hz, 1 kHz e 8 kHz; erro absoluto abaixo de 0,002 para amplitude 0,2, fora da borda inicial. Razão de frames, fase contínua e oposição L/R verificadas. Senoide de 30 kHz em 96 kHz atenuada abaixo de RMS 0,001 ao converter para 48 kHz.
* Caminho do conversor e processamento repetido do gate: **0 bytes gerenciados alocados na thread medida após preparação**. Isso não mede todo o consumo de memória do processo ou da API WASAPI.
* Preenchimento inicial verificado com render buffer de 970 frames em 44,1 kHz e entrada em 48 kHz: não inicia sem entrada suficiente para o buffer completo, blocos DSP e lookahead FIR.
* Gate: ruído sintético baixo atenuado em mais de 80 dB, abertura de nota, hold, release e bypass exatamente neutro verificados. Funciona com AMP/CAB em bypass; eco de delay persiste depois que o gate fecha. Valores inválidos rejeitados. Presets novos preservam ajustes; antigos ficam com gate desligado.
* Smoke **WPF real** aprovado: potenciômetros, capacidades de AMP, teclas/roda, preset com gate/FX/EQ, afinador e geração de imagem da interface. Dados de teste em diretório isolado; sem capturar áudio nem alterar presets pessoais.

## Dispositivos físicos

Seis sessões de **10 segundos**, três por sentido, com NAM LSTM, IR, EQ, chorus/delay/reverb, gate e afinador ativos, mantendo **saída matemática do app em zero**. Um segundo cliente compartilhou a captura e outro compartilhou a reprodução. As sessões foram paradas e reiniciadas com pedidos de período 0, 128 e −1. No pedido 128, o motor ignorou os eventos para testar exclusivamente o fallback por consulta periódica; continuou funcionando por 10 s (o timeout antigo encerrava após 2 s sem evento).

| Caminho | Períodos reais entrada/saída | Faltas por sessão | Descartes | Descontinuidades por sessão |
|---|---|---|---|---|
| USB-Audio 44,1 kHz → T27C310/AMD 48 kHz | 441 / 480 frames | 0 / 0 / 0 | 0 / 0 / 0 | 3 / 9 / 1 |
| USB Audio Device 48 kHz → USB-Audio 44,1 kHz | 480 / 441 frames | 191 / 0 / 0 | 0 / 0 / 0 | 3 / 42 / 1 |

Buffers reais: 970 frames em 44,1 kHz e 1056 em 48 kHz. O pedido de 128 frames foi limitado ao mínimo real do driver, sem inventar suporte a 128. Não foi necessário o fallback de inicialização WASAPI padrão nesses endpoints. O segundo cliente recebeu dados em todas as sessões. Não houve exceção nem encerramento espontâneo.

**Limites:** o caminho inverso ainda apresentou 191 frames sem entrada em uma das sessões; houve flags de descontinuidade do driver em ambos os sentidos, especialmente no modo de teste sem eventos. Portanto estes resultados não comprovam áudio sem estalos ou jitter. Não houve audição/execução de guitarra, medição de latência total, gravação real no BandLab, teste físico de horas, suspensão/retomada ou desconexão/reconexão USB. O gate não elimina ruído durante uma nota nem torna dry um sinal USB já processado pela pedaleira.

Para repetir apenas a parte física, após compilar:

```powershell
$env:GUITARDSP_TEST_INPUT = '2- USB-Audio'
$env:GUITARDSP_TEST_OUTPUT = 'T27C310'
$env:GUITARDSP_TEST_SECONDS = '10'
dotnet run --project tests/GuitarDsp.Tests -c Release --no-build -- . --audio-smoke --audio-only --devices
```

Os relatórios das versões anteriores abaixo descrevem o comportamento daquelas versões; a 0.5 substitui a exigência de taxas iguais e acrescenta compensação de relógios.

---

# Validação da versão 0.4

Data: **12 de dezembro de 2026**. Build Release com **0 avisos e 0 erros**. Mesma DLL NAM e mesmos oito arquivos de timbres. Logs em `validation/v0.4-tests.txt` e `validation/v0.4-audio-smoke.txt`. Validações anteriores preservadas abaixo.

## Afinador

* **35 testes aprovados, 0 falhas** na execução com enumeração e smoke de áudio; inclui os 25 testes anteriores sem hardware e oito novos testes de afinação/análise, mais enumeração e coexistência WASAPI.
* Catálogo de 16 opções verificado: alvos E padrão/Drop D/Drop C/sete cordas, nomes com oitava e frequências conhecidas E2/C2. Cálculo de cents positivos/negativos, alvo manual, calibração A4 e oitava errada de +1200 cents verificados.
* Detector exercitado com todas as notas abertas distintas do catálogo em 8000/11025/12000 Hz de análise, com offsets −19/0/+17 cents. Pior erro de senoide nesse conjunto: **1,477 cents**. Isso não mede precisão com guitarra real ou conversor físico.
* Sinais sintéticos com harmônicos, decaimento e offset DC detectados; silêncio, DC puro, sinal abaixo do piso e ruído aperiódico do ensaio recusados.
* Captura simulada em 44,1/48/96 kHz passou pelo filtro/decimador e trabalhador real de análise. Desligar/ligar exigiu uma janela nova; notas antigas foram invalidadas por geração.
* `Push` da captura e análise repetida alocaram 0 bytes gerenciados na thread medida após aquecimento. Publicação dos resultados ocorre na thread separada. Nenhuma cópia de janela ou cálculo de pitch acontece na thread de áudio.
* Preferências de afinador salvas separadamente do Tone; JSON anterior sem Tuner continuou válido e preservou os ganhos. Teste WPF conferiu todas as opções/cordas, calibração, direções apertar/afrouxar, centro verde, detecção de oitava errada e todas as combinações do mute temporário/normal. Fechar o painel restaurou o Mudo anterior. Perfil usado: `GUITARDSP_DATA_DIR` temporário.
* Janela renderizada/fechada com código 0. O PNG contém um C2 sintético explicitamente identificado; não é uma captura de detecção de guitarra física.

## WASAPI com análise ativa

Três ciclos com afinador ativo, NAM/IR/EQ/efeitos e saída zerada, junto de capturador/reprodutor secundários. USB 48 kHz: período aceito 480 frames, capacidade 1056 frames IN/OUT, sem fallback. Faltas 1536/1536/1536 frames, descartes 0/0/0, descontinuidades 3/1/1; os contadores incluem abertura/agendamento. Bytes do capturador secundário: 291840/288000/288000. Não foi salvo áudio.

Sem novo ensaio de guitarra real, estabilidade longa, medição física de precisão/frequência, round-trip ou gravação específica no BandLab. Detecção monofônica, faixa pretendida 45–1000 Hz, sujeita a harmônicos dominantes e ruído. O indicador de ±3 cents é relativo à estimativa, não uma garantia de calibração.

---

## Histórico da versão 0.3

Data: **12 de dezembro de 2026**. Build Release com **0 avisos e 0 erros**. Mesma DLL NAM da versão 0.1/0.2. Logs desta versão em `validation/v0.3-tests.txt` e `validation/v0.3-audio-smoke.txt`.

## Potenciômetros, EQ e presets

* EQ neutro preserva as amostras exatamente. O Drive básico com Bright/Sag neutros produz a mesma expressão de saturação da versão anterior.
* Bass/Mid/Treble/Presence/Depth verificados com senoides e medição RMS independentes em 44,1/48/96 kHz: ganho de médios em 750 Hz com erro inferior a 0,04 dB; shelves elevam as frequências previstas e preservam as regiões opostas. Cortes também verificados.
* Alterações de EQ produziram saídas idênticas em blocos de 128 e 17 amostras, com transição no mesmo instante. Saída finita e limitada no ensaio de mudanças extremas. EQ + Drive básico alocaram 0 bytes gerenciados em 1000 blocos após aquecimento.
* Bright elevou a energia de uma senoide de alta frequência antes da saturação; Sag reduziu o drive sustentado. Esses controles não alteraram a saída NAM. AMP em bypass ignorou EQ/Volume/Bright/Sag; Volume +6 dB foi comparado com o fator linear esperado.
* Capacidades declaradas de Drive básico/NAM/EQ desligado/bypass testadas. Presets com novos valores foram salvos/lidos; presets anteriores sem Amp preservaram Gain/Master e assumiram EQ neutro. Valores inválidos foram recusados.
* Teste WPF em diretório isolado: knobs responderam a teclas e roda do mouse, reset e UI Automation; a seleção Drive básico/NAM habilitou/desabilitou os controles corretos. Knob indisponível recusou alteração via Automation. EQ desligado e AMP bypass também desabilitaram o conjunto esperado. Preset com EQ, Volume, Bright/Sag e efeitos foi salvo e restaurado pela interface com igualdade de valores.
* A renderização da janela e o fechamento retornaram código 0. Arraste físico contínuo e uso auditivo ainda precisam de avaliação interativa; o teste não automatizou cada gesto de mouse/Shift.

Não foram medidos round-trip nem fidelidade aos knobs dos amplificadores originais. Os controles de EQ são explicitamente do GuitarDSP e não se deduzem pelo nome do modelo. As validações históricas abaixo foram preservadas.

## Áudio compartilhado com os novos controles

**27 testes aprovados, 0 falhas** na execução com enumeração e smoke de áudio. Em três ciclos de 1,5 segundo, NAM + IR + EQ não neutro + Volume −3 dB + chorus/delay/reverb processaram com saída zerada, enquanto outros clientes compartilhavam captura e reprodução. A interface USB de 48 kHz manteve período aceito de 480 frames e capacidade de 1056 frames em IN/OUT, sem fallback.

Faltas: 1536/1536/2016 frames; descartes: 0/0/0; descontinuidades: 3/1/1. Bytes recebidos pelo capturador secundário: 291840/289920/288000. Os contadores incluem abertura/agendamento e não certificam ausência de estalos em uso audível. Nenhum áudio capturado foi salvo. Latência total, sessão longa, timbre subjetivo e integração real no BandLab continuam sem nova medição.

---

## Histórico da versão 0.2

Data: **12 de dezembro de 2026**. Build WPF/Release concluído com **0 avisos e 0 erros**. A DLL NAM é a mesma da versão 0.1. Abaixo estão os testes adicionais; a validação histórica de 0.1 foi preservada depois desta seção.

## Novos timbres e efeitos

* Quatro NAMs e quatro IRs do pacote `assets/factory` tiveram SHA-256 verificado, carga nativa e processamento de 9001 amostras em blocos parciais. Todos geraram saída finita e não nula em **48000 Hz**. Os modelos NAM originais são versão 0.5.0/WaveNet e não declaram a taxa de treino. Não foi acrescentado sample_rate nem alterados os pesos. Timbre/afinação e fidelidade ao equipamento original não foram avaliados pelo ouvido.
* `SeedFactory` foi executado duas vezes em biblioteca temporária: quatro modelos/quatro IRs, sem duplicar opções nem substituir a última configuração ou presets existentes. Créditos e avisos ficam nos tooltips. O IR sintético anterior continua disponível.
* Efeitos desligados preservam as amostras estéreo exatamente, sem espera adicional de bloco no caminho dry.
* Delay de 50 ms/feedback 50%/Mix 50%, a 48 kHz: primeiro eco em 2400 amostras e amplitudes verificadas em 0,5 / 0,25 / 0,125 nas repetições. Teste de referência independente, não apenas teste de abertura.
* Chorus: passagem dry imediata, sinal wet atrasado e diferença de modulação entre L/R verificadas.
* Reverb: cauda finita e decrescente em 44,1/48/96 kHz, com saídas L/R diferentes. O controle de duração é aproximado; não é medição acústica de RT60.
* Os três efeitos juntos produziram saída idêntica para blocos de 128 e 31 amostras. Processamento gerenciado dos efeitos alocou **0 bytes** no teste de 1000 blocos após aquecimento; isso não afirma que todo o app ou todos os NAMs nunca aloquem.
* Presets com efeitos salvos/recarregados; JSON da versão 0.1 sem Effects continua válido, preserva ganhos e assume efeitos desligados. Parâmetros fora dos limites e NaN recusados.
* Log inicial: `validation/v0.2-tests.txt`, **20 testes aprovados** incluindo enumeração de dispositivos. A janela abriu/fechou com código 0 usando pasta de dados de teste; os oito arquivos foram instalados nela. Não se alterou a biblioteca real do usuário nesses ensaios.
* O executável publicado também selecionou Fender/Emerald pelos dropdowns, alterou todos os controles de efeitos, salvou um preset pela interface, mudou o estado e recarregou o preset. Os valores restaurados e o JSON foram comparados com a seleção original; código de saída 0. O teste usa `GUITARDSP_DATA_DIR` e não inicia streams nem escreve na biblioteca real. O flag `--smoke-test` agora exige esse diretório explícito.

Os testes não substituem tocar guitarra e ouvir os efeitos. Não há nova medição de round-trip nem sessão real no BandLab. Desempenho prolongado continua pendente.

## WASAPI com efeitos ativos

`validation/v0.2-audio-smoke.txt`: **21 testes aprovados, 0 falhas**, incluindo três ciclos com NAM + IR + chorus + delay + reverb ativos, saída matematicamente zerada e clientes secundários compartilhando captura/reprodução. Interface USB 48 kHz: períodos aceitos de 480 frames e capacidade de 1056 frames em entrada/saída, sem fallback. Pedir 128 frames continuou limitado a 480 pelo driver.

Nos três ciclos curtos, faltas de entrada: 2016/2016/1536 frames; descartes: 0/0/0; descontinuidades: 2/1/1. Bytes observados pelo segundo capturador: 293760/288000/288000. Abertura e eventos de agendamento estão incluídos nos contadores; não se conclui ausência de estalos em uso audível nem estabilidade de longo prazo. Nenhum áudio capturado foi salvo.

---

## Histórico da versão 0.1

Data: **12 de dezembro de 2026**. Windows x64, build 22631; .NET SDK 11.0.100 compilando para .NET 10/WPF; runtime 10.0.15. Esta validação não mede latência entre entrada e saída.

## Compilação

* Solução completa compilada em Release, **0 avisos e 0 erros**.
* DLL x64 compilada do NAM Core 0.6.2/Eigen fixados, via CMake/Ninja + GCC 16.2.0 do w64devkit 2.12.0. `NAM_SAMPLE_FLOAT`, `NAM_ENABLE_A2_FAST`, `EIGEN_MPL2_ONLY`; runtimes C++ estáticos. Alvo x64/SSE2, sem exigência de AVX.
* SHA-256 da DLL entregue: `9e1308328ceca2fa12da2a76a469f1621b6bf67ce339421cba17a3b287e691ba`.
* NAudio.Core/WASAPI 3.3.0 restaurados do NuGet. Usadas as APIs reais `MMDevice.CreateAudioClient`, `GetSharedModeEnginePeriod`, `InitializeSharedAudioStream`, `AudioCaptureClient` e `AudioRenderClient`.
* Caminho MSVC fornecido em CMake e `.vcxproj`, mas não validado por compilação: o Visual Studio local não continha os headers/bibliotecas C++/Windows SDK necessários. Nenhum instalador foi executado na máquina.

## DSP, arquivos e persistência

**13 testes aprovados, 0 falhas** na execução com enumeração e smoke de áudio. `validation/engine-tests.txt` contém o log; `validation/build.txt` registra o fluxo de build, 11 testes sem hardware e publicação. O teste de hardware é opcional; a execução padrão testa DSP/persistência sem abrir streams físicos.

1. Seleção de período com mínimo/máximo/fundamental; arredondamento e limites.
2. Conversão PCM16/24/32 e float32; valores negativos em PCM24 e saneamento de NaN.
3. Fila limitada: ordem, descarte do mais antigo e falta de frames.
4. IR estéreo curto comparado amostra a amostra com convolução de referência, incluindo blocos parciais.
5. IR de 2048 taps/FFT comparado com convolução direta; 9001 amostras, blocos de 113, tolerância absoluta 1e−5.
6. IR de 44,1 kHz adaptado para 48 kHz: saída finita, não nula e reprodutível. Qualidade auditiva dessa adaptação não avaliada.
7. Modelos upstream `lstm.nam`, `wavenet_a1_standard.nam`, `A2.nam`: carga, processamento finito, saída não nula e repetível.
8. Modelo inválido e taxa de treino incompatível: erro gerenciado, sem propagar exceção C++ pela ABI.
9. Bypass AMP/CAB independente e limite de saída ±0,98 verificados numericamente.
10. Importação NAM/IR, SHA-256/deduplicação, caminhos Unicode, persistência de preset e proteção contra referências fora da biblioteca; JSON inválido preservado.
11. WAV malformado e IR acima de um segundo recusados.
12. Enumeração dos endpoints WASAPI reais.
13. Duplex compartilhado, coexistência com outro capturador/reprodutor e três ciclos de reinício, com saída muda.

## Interface

Janela WPF instanciada, layout renderizado para PNG e fechamento concluído com código 0, incluindo o executável publicado. Biblioteca inicial e seletores populados. Falhas encontradas na inicialização/fechamento do teste visual foram corrigidas. `GuitarDSP-interface.png` é uma captura do WPF, não um mockup.

Não foram automatizados todos os cliques e diálogos de arquivo. Os serviços de importação/presets foram exercitados pelos testes acima. Falta avaliação interativa em outras resoluções/escalas e sessões prolongadas.

## Dispositivos e coexistência

Encontrados 3 endpoints de captura e 5 de reprodução. Teste: `Microfone (3- USB Audio Device)` → `Alto-falantes (3- USB Audio Device)`, ambos 48 kHz. NAM LSTM + IR próprio ativos, `Muted = true`: **toda saída enviada ao dispositivo foi zero**. Nenhum áudio foi salvo; o segundo capturador só contou bytes recebidos.

| Solicitação | Período aceito IN / OUT | Capacidade IN / OUT | Resultado |
|---|---:|---:|---|
| Mínimo do driver | 480 / 480 frames | 1056 / 1056 frames | IAudioClient3 compartilhado |
| 128 frames | 480 / 480 frames | 1056 / 1056 frames | Limitado pelo driver |
| Padrão do driver | 480 / 480 frames | 1056 / 1056 frames | IAudioClient3 compartilhado |

Em cada ciclo, outro `WasapiRecorder` capturou a mesma entrada enquanto outro `WasapiPlayer` reproduziu silêncio na mesma saída por 1,5 segundo. Bytes observados pelo segundo capturador: 291840, 288000 e 289920. Sem fallback de inicialização. **480 frames a 48 kHz = 10 ms de periodicidade**, não latência total.

Contadores: 1536/2016/1536 frames sem entrada disponível, zero descartes e 3/1/1 descontinuidades. Incluem abertura dos streams; os ensaios curtos não estabelecem se houve falhas depois da estabilização. Não se conclui ausência de estalos ou estabilidade prolongada. O fallback padrão existe no código, mas não foi forçado/testado em driver sem IAudioClient3.

## O que falta validar no uso final

* Ouvir guitarra real com NAM/IR; conferir timbre, ruído, nível e resposta ao tocar.
* Gravar de fato no BandLab com monitor wet e backing. Clientes NAudio secundários testam coexistência no Windows, não o comportamento específico do navegador/BandLab.
* Medir round-trip por loopback físico. Não há medição ou promessa de latência igual à do AmpliTube.
* Sessão longa, drift entre interfaces diferentes, CPU elevada, desconexões e suspensão do Windows. Erros detectados encerram o monitor; não há recuperação automática.
* Outros NAMs, formatos extensíveis, drivers/formatos e todos os cliques de UI. Compatibilidade limitada ao motor fixado e ao que este MVP realmente aceita.

## Referências verificadas

* [NAudio WASAPI 3.3.0 no NuGet](https://www.nuget.org/packages/NAudio.Wasapi/3.3.0) e [fontes da versão](https://github.com/naudio/NAudio/tree/v3.3.0).
* [NAM Core 0.6.2](https://github.com/sdatkinson/NeuralAmpModelerCore/tree/v0.6.2): `get_dsp.h`, `dsp.h`, `linear.h`, `wav.cpp` inspecionados; ponte compilada contra esses headers.
* [Contrato Microsoft de InitializeSharedAudioStream](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient3-initializesharedaudiostream): períodos válidos, compartilhamento e buffer determinado pelo motor.
