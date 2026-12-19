# Áudio e pitch otimizados — GuitarDSP 0.16

## Resposta ao vivo (0.16)

Opção global experimental no painel de áudio, desligada inicialmente e fixa por sessão. Pitch/Drop/Afinação compartilham uma única análise longa e síntese com âncora em 7/8; referência de 783 amostras/16,31 ms a 48 kHz. Filter Lab usa uma única suavização de movimento de 2 ms e ataque de 0,5 ms; MonoSynth acompanha estimativas válidas mais rapidamente. Os perfis anteriores continuam disponíveis sem a opção. Filas, proteção, resampling e NAM permanecem inalterados. Consulta de períodos IAudioClient3 antes de iniciar e seleção opcional da saída da mesma interface. Pitch ABI 3; NAM ABI 2, mesmo hash. Resultados sintéticos, testes de execução e ensaios compartilhados desta revisão em [VALIDATION.md](VALIDATION.md); guia e limitações em [USB-LIVE.md](USB-LIVE.md). As seções abaixo registram o comportamento das versões anteriores quando Ao vivo está desligado.

## Resposta rápida da afinação (0.13.1)

O novo seletor **Qualidade / Rápida · EXP** é aplicado ao iniciar o monitor e salvo no preset. Qualidade mantém a 0.13. Rápida conserva análise 4096/síntese 512/hop 256 a 48 kHz, mas ancora fases e reconstrução em 3/4 da análise, em vez de 1/2. O ganho de síntese compensa a janela de análise na região escolhida. Isso reduz o atraso de referência de 2319 para 1295 amostras, incluindo o quantum de 16: **48,31→26,98 ms a 48 kHz**. Up/Drop, filas e agendamento não foram alterados. A análise não foi encurtada para 2048: essa tentativa apresentou desvios de dezenas de cents em acordes graves.

A reconstrução posterior pode alterar mais timbre e transientes. Nos testes sintéticos de notas E2/A2/C#3, com fases iniciais diferentes, transpostos −1/−2/−4 st em 44,1/48 kHz, o maior erro foi 1,46 cents. Os ataques gaussianos de E2 e A4 transpostos −2/−4 responderam 21–26 ms antes pelo critério RMS usado; não é medição física nem garantia perceptual para toda guitarra. O modo é experimental e optativo; os presets antigos continuam em Qualidade. Não há detecção de notas isoladas/acordes nem troca automática entre modos.

O perfil é fixo por sessão, sem reinicialização nativa no laço de áudio. A UI bloqueia o seletor enquanto o monitor está aberto. Por API, alterações de Response no DspControls só entram ao criar uma nova DspChain. A DLL de pitch passa para ABI 2; a DLL NAM ABI 2 segue com o mesmo hash. Extraia sempre as duas DLLs do pacote inteiro. Os ensaios de estabilidade WASAPI da 0.13 abaixo são históricos: na 0.13.1 foram usados testes offline e da interface, sem abrir áudio adicional durante a sessão do usuário.

O monitor continua em **WASAPI compartilhado**: o GuitarDSP ouve/processa a entrada física e o BandLab pode abrir a mesma entrada para gravar dry e reproduzir sua backing track. Não há driver virtual, ASIO ou modo exclusivo. Mantenha o monitor da pista do BandLab desligado.

## Entrega de áudio separada do cálculo

Na 0.12, a mesma thread atendia captura, NAM, IR, pitches e reprodução. Um bloco de cálculo ou atraso de agendamento podia segurar a reposição do dispositivo. A 0.13 usa uma thread de I/O para captura/entrega e outra para DSP. Duas filas de produtor/consumidor únicos publicam somente quadros completos, sem bloqueios nem sobrescrever dados que a outra thread ainda está lendo.

O I/O solicita MMCSS Pro Audio/HIGH; o DSP solicita MMCSS Audio/HIGH. Falhas são informadas e há fallback de prioridade apenas nessas threads. A prioridade do processo e a configuração de energia/registro do Windows não são alteradas. O afinador continua analisando a captura dry em seu trabalhador separado.

O DSP prepara áudio antes de a reprodução começar; o cliente de saída é iniciado com áudio preparado no buffer. Depois, a thread de entrega só copia/codifica amostras prontas. O contador de esvaziamento continua verificando a saída antes das reposições; os cortes não são ocultados com preenchimento silencioso durante o monitor ativo.

## Filas e reserva

A reserva escolhida passa a proteger **áudio wet já calculado**, retirando a parcela equivalente da antiga fila de captura. O controle PI considera a captura, amostras em processamento, wet pronto e buffer do dispositivo, na linha de tempo do I/O. Assim, a passagem de uma fila para outra não é confundida com diferença entre relógios.

Exemplo nominal do USB testado, 48 kHz e período real de 480 frames, com reserva de 10 ms:

| Alvo | 0.12 | 0.13 |
|---|---:|---:|
| Captura | 1152 frames | 160 frames |
| Wet pronto | — | 992 frames |
| Saída inicial | 1056 frames | 576 frames |

Captura + wet mantêm o mesmo alvo equivalente de 1152 frames. Com reserva preparada suficiente, o alvo de saída começa em um período + 2 ms e pode crescer automaticamente, conforme os atrasos observados, até a capacidade real do driver. Com reserva 0, mantém o alvo original do driver; a redução inicial de um período não ficou estável no ensaio sem reserva. A capacidade alocada não foi inventada nem reduzida. Em endpoints com períodos muito pequenos, há um piso para a captura/FIR; consulte os valores reais do seu dispositivo.

Esses números são **alvos de filas**, não latência física medida. O painel mostra as ocupações atuais em ms, incluindo wet pronto. Conversores, resampling, período do Windows e resposta temporal do IR acrescentam outras parcelas.

## Um rack compartilhado de transposição

Afinação digital, Up e Drop mantêm controles e envelopes independentes, mas os intervalos são combinados antes da síntese. Com ambos os mixes em 100%, só uma voz precisa ser reconstruída. Por exemplo: afinação −2 + Up +12 + Drop −12 resulta em −2 semitons, sem atravessar três vocoders em série.

Mixes parciais geram até quatro vozes alinhadas no mesmo processamento, preservando os sinais seco/transpostos. Isso pode aumentar CPU, mas não soma o atraso de três efeitos. Históricos separados são mantidos durante os retornos dos bends para evitar saltos de fase. Combinações que cancelam todos os intervalos voltam ao caminho dry após o fade.

A análise longa continua resolvendo as notas; somente a reconstrução usa uma janela central menor. O rack usa phase locking entre os bins de cada parcial para manter a coerência de fase nessa reconstrução curta. O DSP é próprio MIT; somente a FFT vem de **Signalsmith Linear 0.6.6**, também MIT. NAM e a DLL ABI 2 permanecem intactos. O aplicativo inclui agora também **GuitarDsp.Pitch.dll**; extraia o pacote inteiro.

Referências de buffering a 48 kHz:

| Uso | 0.12 | 0.13 |
|---|---:|---:|
| Up ou Drop | janela 42,67 ms | 1295 amostras / 26,98 ms |
| Afinação digital | janela 85,33 ms | 2319 amostras / 48,31 ms |
| Afinação + Up + Drop | soma de janelas 170,67 ms | 48,31 ms compartilhados |

A 0.13 inclui nessas referências o bloco de automação de 16 amostras. Os tamanhos de análise/síntese são adaptados à taxa do modelo; não se fixa um valor de ms incorreto quando o DSP opera em outra taxa. O painel mostra o buffering do modo em uso, inclusive no retorno e na transição entre análises. Continua sendo **referência de software, não medição física de ida/volta**.

No teste de um ataque gaussiano sintético de 440 Hz, o pico da envoltória mudou de 34,15 para 27,75 ms com Up, de 62,92 para 48,88 ms com afinação e de 150,77 para 48,88 ms com os três. Isso mede aquele sinal e critério de pico, não a resposta de toda guitarra nem latência do hardware. O timbre, os ataques e os acordes ainda podem sofrer alterações; não há preservação de formantes ou retuning individual de cordas.

## Uso e verificação

Comece com reserva de 10 ms e veja os contadores. Se o dispositivo exigir mais margem, 20 ms continua disponível. 0 ms tem menos proteção. O período solicitado é arredondado ao suporte real do driver: um dispositivo de período mínimo de 480 frames não passa a operar em 128 só pela seleção do menu.

Testes e resultados do equipamento disponível estão em [VALIDATION.md](VALIDATION.md), incluindo os limites: outro cliente WASAPI foi usado simultaneamente, sem gravar áudio, mas não houve medição física de ida/volta ou teste no navegador BandLab.

Comandos úteis, após compilar:

```powershell
dotnet run --project tests/GuitarDsp.Tests -c Release -- --duplex-only
dotnet run --project tests/GuitarDsp.Tests -c Release -- --pedals-only
dotnet run --project tests/GuitarDsp.Tests -c Release -- --perf-only --pedals-only --drop-perf
```

`--pitch-eval` é um diagnóstico offline de precisão/custo por janela. Para refazer a DLL use `Build.ps1` com CMake/toolchain; `-SkipNative` requer as duas DLLs já compiladas.
