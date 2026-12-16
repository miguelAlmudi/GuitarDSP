# Pedais — GuitarDSP 0.10

**Atualização 0.13:** o aplicativo usa um rack de pitch compartilhado com FFT nativa, síntese curta e fases coerentes, preservando os controles. As descrições abaixo sobre FFT NAudio/2048-4096 pertencem ao algoritmo anterior, mantido no código para comparação. A arquitetura atual e os atrasos estão em [AUDIO-PERFORMANCE.md](AUDIO-PERFORMANCE.md).


Interface responsiva, rolagem, gestos dos knobs e painéis: [LAYOUT.md](LAYOUT.md).

Novo wah com tecla independente: [WAH.md](WAH.md).

## Usar o pitch por tecla

Ative **PITCH**, deixe **Space** em Tecla local e mantenha o GuitarDSP em primeiro plano. Segure Espaço para subir ou descer até o **Intervalo** escolhido e solte para retornar ao som original. **Subida** e **Retorno** têm tempos independentes de 10 a 2000 ms. Intervalo: −24 a +24 semitons. Mix 100% é só o sinal transposto; reduza para misturar o original.

Exemplos: +12 st, subida 180 ms e retorno 250 ms para uma oitava acima; −12 st, subida 400 ms e retorno 700 ms para uma descida lenta. Também há F1–F12 e A–Z. **Alternar ao apertar** mantém o efeito até o próximo toque. O botão na tela funciona com o mouse nos dois modos.

O atalho é **local à janela**, conforme solicitado. Não há hook global, driver nem controle do firmware UltraRig/Tank-G. Campos de texto e seletores preservam o uso normal do teclado. Ao trocar de janela, parar o monitor, desligar o pitch, mudar a tecla/modo ou carregar um preset, o comando é liberado. Repetição automática da tecla não alterna o efeito. Quando o pitch está habilitado, o Espaço é consumido antes de chegar ao botão de parar o monitor.

O pitch usa um **phase vocoder próprio**, janela Hann de 2048 amostras, hop 256 e FFT do NAudio. A janela corresponde a aproximadamente **46,4 ms em 44,1 kHz / 42,7 ms em 48 kHz / 21,3 ms em 96 kHz**. Esses números descrevem a análise do algoritmo, **não são latência total medida** nem promessa de atraso exato. A transformação e as transições espalham ataques no tempo. Sem acionamento e após o retorno/crossfade, o áudio volta ao caminho direto, sem esse atraso adicional. O crossfade de mix leva até 12 ms após alcançar zero. Ativar/soltar pode mudar a sensação temporal; reduzir Mix pode produzir interferência entre dry e wet atrasado.

Não há preservação de formantes, detecção de acordes ou garantia de qualidade de um pedal comercial. Ataques, acordes complexos e saltos extremos podem soar metálicos ou difusos. É um efeito criativo experimental; experimente primeiro uma nota por vez. Subida/Retorno controlam a trajetória interna em semitons, não o tempo acústico total ouvido. O campo “ACIONADO” mostra o intervalo alvo.

## Filter Lab

Banco virtual com oito algoritmos originais, inspirado no conceito de filtros/synths e controles da [Line 6 FM4](https://line6.com/data/l/0a06000fad0e4589428228ae5/application/pdf/FM4%20User%20Manual%20-%20English.pdf). Não contém código, modelos, presets ou logotipos da Line 6, não reproduz os 16 algoritmos da FM4 e não importa arquivos de presets do aparelho. “Habilitar” liga o banco de efeitos do GuitarDSP, não uma conexão com hardware externo.

| Modo | Resultado e controles |
|---|---|
| Envelope ↑ | Auto wah que abre com a intensidade da palhetada. Freq, Q, Sens, Depth e Mix. |
| Envelope ↓ | Filtro que fecha ao tocar mais forte; mesmos controles. |
| Auto wah | Varredura senoidal. Speed em ciclos por segundo, Depth controla a excursão. |
| Step | Sequência própria de oito frequências. Speed em passos por segundo. |
| Vowel | Dois formantes animados por LFO. Freq desloca ambos; Q ajusta largura; Speed e Mix. |
| Sample & hold | Frequências aleatórias, suavizadas. Speed em mudanças por segundo. |
| Ring mod | Portadora senoidal metálica; Freq e Q não têm o mesmo papel de um wah: Q fica indisponível neste modo; Speed e Depth modulam a portadora. |
| Mono synth | Oscilador saw com correção polyBLEP + sub seno, seguido de filtro. Rastreamento simples por cruzamento de zero, monofônico e experimental. Speed/Depth movem o filtro. |

A–D são **ajustes rápidos de fábrica**: Funk, Wah, Step e Synth. Eles substituem somente os parâmetros do Filter Lab e o ligam. Para guardar suas próprias combinações, use **Salvar preset**. Não são quatro memórias programáveis como no equipamento original. Alterações de modo fazem um crossfade para evitar a troca abrupta dos filtros.

No synth, notas isoladas com sinal limpo e captador do braço tendem a facilitar o rastreamento. Distorção já aplicada na entrada USB, acordes e ruído podem confundi-lo. Os controles sem função no modo escolhido ficam desabilitados.

## Outros pedais incluídos

- **Compressor** antes do pitch e do AMP: Threshold −50 a −6 dB, Ratio 1:1 a 10:1 e Makeup 0 a 12 dB. Detector de pico, ataque 5 ms e release 100 ms fixos, sem lookahead. Pode aumentar a percepção de ruído.
- **Phaser** estéreo de seis estágios: Speed, Depth, Mix e Feedback. Os canais têm pequena diferença de fase no LFO.
- **Tremolo / Pan**: Speed, Depth e Stereo. Stereo 0% modula os canais juntos; 100% os modula em oposição. Preserva os canais recebidos, sem cruzá-los. Não cria largura a partir de silêncio em um dos canais.
- Chorus, delay, reverb Room e noise gate anteriores continuam disponíveis.

## Cadeia fixa com caixa no final

A ordem do áudio e dos cartões na tela é: **Compressor → Afinação Digital → Pitch Up → Pitch Drop → Wah → Filter Lab → Gain → AMP → EQ/Volume → Noise Gate → Phaser → Tremolo → Chorus → Delay → Reverb → Caixa/IR → Master/limite de saída**. O afinador e o detector do gate continuam lendo a entrada dry original em paralelo. O BandLab recebe a mesma entrada física, independente do processamento do GuitarDSP.

Na **0.7.1**, o CAB fica sempre depois de todos os pedais, conforme solicitado, e seu cartão aparece logo depois de Chorus/Delay/Reverb. O seletor de posição foi removido. O gate fica depois do AMP e antes das modulações/ambiências para controlar o ruído do modelo e preservar as caudas. Essa é a cadeia escolhida para este aplicativo; outras ordens são possíveis em equipamentos e estúdios.

A caixa usa dois estados independentes de convolução: IR esquerdo no canal esquerdo, IR direito no direito; IR mono é aplicado a ambos. Não soma os efeitos estéreo para mono. É convolução estéreo diagonal, não matriz de quatro IRs “true stereo”. O bypass CAB continua independente; a resposta permanece aquecida durante o bypass. Trocar o arquivo IR exige parar o monitor.

Presets antigos passam a usar a cadeia fixa, inclusive os que tinham o campo de posição configurado antes dos efeitos. Esse campo obsoleto é ignorado ao ler e omitido ao salvar, mantendo os demais controles, modelos, IRs e nomes dos presets. O timbre de um preset que usava a caixa antes das modulações pode mudar com a nova ordem.

## Persistência, build e teste

Todos os parâmetros e habilitações são salvos no timbre/preset local. A tecla e o modo momentâneo/alternar ficam em preferências separadas. A tecla pressionada e a alternância ativa **não são gravadas**. Configurações anteriores carregam os novos pedais desligados; biblioteca e presets pessoais são preservados. O TonePack Vol.1 permanece incluído.

Execute `./Build.ps1 -SkipNative` para compilar, testar e publicar usando a DLL incluída. A v0.7 não altera a ABI nativa 2. Mais detalhes em README.md. Para testes focados: `dotnet run --project tests/GuitarDsp.Tests -c Release -- . --pedals-only`. Para desempenho sintético: `--perf-only --pedal-perf`. Para UI: defina `GUITARDSP_DATA_DIR` para uma pasta de teste e execute `GuitarDSP.exe --smoke-test caminho-absoluto.png`. Sem a variável, o modo de teste de UI é recusado.

O ensaio WASAPI permanece opcional e sai mudo, sem salvar gravação. Defina `GUITARDSP_TEST_INPUT`, `GUITARDSP_TEST_OUTPUT`, opcionalmente `GUITARDSP_TEST_MODEL`, `GUITARDSP_TEST_CHANNEL` (base zero), `GUITARDSP_TEST_SECONDS` e `GUITARDSP_TEST_PEDALS=1`; rode `--audio-only --audio-smoke`. Isso testa segundo cliente compartilhado, não o navegador BandLab real. Veja resultados e limites em VALIDATION.md.

O [UltraRig](https://ultrarig.app/) foi consultado como referência do pedido de pitch/expressão. Os efeitos aqui são independentes, executados no PC, e não usam nem alteram o firmware do aparelho.


## 0.12 — Pitch Drop e afinação digital

O novo módulo Drop usa o mesmo DSP do Pitch, com intervalo negativo e acionamento independente. A transposição contínua e o mostrador de processamento estão descritos em [TUNING-DROP.md](TUNING-DROP.md). A cadeia agora inclui Afinação Digital → Up → Drop antes do Wah.
