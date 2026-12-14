# Áudio e noise gate

## Filas menores com proteção — 0.10.1

O modo continua sendo **WASAPI compartilhado**, com os mesmos dispositivos e formatos. Nenhum driver virtual, modo exclusivo ou mudança no Windows. Para usar o BandLab, selecione a mesma entrada física e deixe o monitor da pista desligado; o áudio processado do GuitarDSP não é enviado de volta à entrada de gravação. Não é possível desfazer processamento que a própria interface já tenha aplicado à entrada USB.

A entrada conserva um período de serviço, margem para um bloco de 128 amostras/FIR e a **Reserva do app** escolhida. A saída usa um alvo menor que a capacidade quando existe margem: um período mais o maior entre outro período + 2 ms, um bloco convertido + 2 ms e a reserva selecionada. O alvo é limitado pela capacidade real. A reserva reforça ambas as filas, nas respectivas taxas; não é um atraso total fixo nem uma medição física. Preferências e presets antigos são preservados.

Exemplo com o USB consultado em 48 kHz, período de 480 e capacidade de 1056 frames: a entrada com reserva de 10 ms passa de alvo 1344 para **1152 frames** (28 → 24 ms). A saída conserva **1056 frames** (22 ms): os ensaios com alvos mais agressivos observaram esvaziamentos durante picos e essa margem foi preservada. Com reserva de 0 ms, os alvos são 672 e 1056 frames; com 20 ms, 1632 e 1056. Um dispositivo com capacidade maior que o alvo calculado não precisa ser preenchido até o limite. Esses alvos não devem ser somados como se fossem latência de ida e volta medida: ocupação, blocos, fase entre dispositivos e conversores também participam.

A saída entrega pacotes de até um bloco DSP convertido (128 frames a 48 kHz), limitados ao período do driver, para não reter o primeiro pacote enquanto calcula toda uma reposição longa. O conversor prevê os frames de captura necessários, incluindo a fase atual, FIR e arredondamento a blocos. Depois da partida, se ainda falta captura, o app espera o pacote enquanto o áudio já enfileirado continua tocando, em vez de consumir zeros imediatamente. Não descarta trechos intencionalmente para encurtar a fila.

O controle PI de relógios tem anti-windup, suavização, limite de ±0,2% e passo em tempo de áudio gerado. Atualiza uma vez por reposição, independentemente dos pequenos pacotes; espera sem dados não avança o controlador. Isso elimina o déficit permanente que o controle proporcional anterior mantinha com uma entrada mais lenta. Preservar a reserva pode aumentar o atraso em certos casos de drift, portanto não se afirma redução universal.

Antes de iniciar captura/reprodução, uma cadeia temporária muda processa 64 blocos de zeros com os efeitos ativos para preparar caminhos JIT/FFT/interoperabilidade. Ela é descartada e a cadeia real é criada nova, sem herdar históricos/caudas/gestos dessa preparação. O runtime desabilita Quick JIT em loops (`TieredCompilationQuickJitForLoops=false`), para compilar esses métodos otimizados na primeira execução. Pode aumentar o trabalho de partida e altera a estratégia de otimização do runtime; não torna o Windows um sistema de tempo real. Referência: [configuração de compilação do .NET](https://learn.microsoft.com/en-us/dotnet/core/runtime-config/compilation).

Processamento lento e despertares atrasados elevam a proteção de saída até a capacidade real. Uma fila observada vazia após a partida também força essa proteção máxima. A proteção **não diminui novamente durante a sessão**, evitando oscilações; parar/iniciar recalcula os alvos. A reserva de entrada não é reduzida automaticamente. Se o sistema ficar sem dados por mais tempo que a reserva disponível, ainda pode haver interrupção; isso não cria áudio que não chegou nem elimina jitter do driver.

A thread de áudio solicita `MMCSS Pro Audio` com prioridade relativa `HIGH` (1). Falhas são informadas no diagnóstico; sem registro MMCSS, usa prioridade alta apenas nessa thread. A prioridade do processo inteiro e dos outros aplicativos não é alterada. A associação MMCSS é devolvida ao parar. O diagnóstico também informa o maior intervalo de atendimento, maior duração de pacote e esvaziamentos observados antes/depois do cálculo DSP. Referência: [AvSetMmThreadPriority](https://learn.microsoft.com/en-us/windows/win32/api/avrt/nf-avrt-avsetmmthreadpriority).

Use **10 ms · equilibrado** para começar. Se estiver estável, compare 0 ms ao tocar. Se houver cortes, tente 20 ms. Em **Diagnóstico**, compare entrada/alvo, saída/alvo, faltas, descartes, saída esvaziou e proteção ampliada. "Esperas de captura" pode crescer sem cortes: significa que uma leitura prematura foi adiada. Descontinuidades são informadas separadamente pelo driver. O custo do pitch ativo e sua janela de 2048 amostras permanecem iguais nesta revisão.

Os testes são reproduzíveis com `dotnet run --project tests/GuitarDsp.Tests -c Release -- . --queues-only`. Para o teste WASAPI já existente, `GUITARDSP_TEST_RESERVE=0`, `10` ou `20` permite comparar reservas; ele mantém saída muda e outro cliente compartilhado, sem gravar áudio pessoal. Veja os resultados e limites em VALIDATION.md.

Referências de API: [dados de áudio enfileirados e preenchimento parcial no WASAPI](https://learn.microsoft.com/en-us/windows/win32/coreaudio/rendering-a-stream) e [períodos suportados em modo compartilhado](https://learn.microsoft.com/en-us/windows-hardware/drivers/audio/low-latency-audio).

## Cortes de áudio e Reserva do app (0.5.1)

O seletor de frames continua sendo um **pedido ao driver**. Se mínimo e máximo forem 480 frames em 48 kHz, escolher 128 ou 256 não muda o período real de 10 ms. Ao iniciar, o app agora mostra os períodos efetivamente aceitos logo abaixo dos dispositivos.

**Reserva do app** controla uma reserva adicional na fila, independente do driver: 0, 10, 20, 40 ou 80 ms. Padrão 10 ms. Pare o monitor para mudar. Para investigar cortes, tente 20 ms e compare a resposta ao tocar. Quanto maior a reserva, maior o atraso potencial. É um parâmetro da fila, **não uma medição de latência física**. Se o processamento não acompanhar o áudio de forma sustentada, aumentar a reserva apenas adia o esgotamento.

O fallback de consulta periódica usa metade do período do dispositivo, limitado a 1–5 ms, e desconta o tempo de processamento desse intervalo, em vez de acrescentar uma espera completa depois da inferência. Enquanto o monitor roda, solicita resolução de timer de 1 ms com `timeBeginPeriod` e devolve a solicitação com `timeEndPeriod` ao parar. Isso pode aumentar o consumo de energia e não garante prazo de execução no Windows. Veja [a documentação da Microsoft](https://learn.microsoft.com/en-us/windows/win32/api/timeapi/nf-timeapi-timebeginperiod). Eventos WASAPI continuam sendo a forma principal de acordar a thread.

O DSP agora prepara as amostras antes de adquirir o buffer de saída WASAPI, para entregá-lo prontamente. A API real `nam::activations::Activation::enable_lut("Tanh", -8, 8, 65537)` do NAM Core 0.6.2 cria uma tabela densa interpolada, inicializada uma única vez antes de carregar modelos. Não usa o `fast_tanh` mais grosseiro. A tabela introduz aproximação numérica; os resultados sintéticos foram comparados à DLL anterior, mas isso não comprova equivalência perceptual de todos os modelos. Modelos, pesos e arquivos importados não são modificados. Código upstream em `vendor/` permanece sem alterações.

A thread de áudio habilita FTZ/DAZ para evitar custo de valores subnormais e restaura seu estado anterior ao sair. A ponte nativa passou para **ABI 2** e exige a DLL que acompanha esta versão. Não misture executáveis/DLLs de releases diferentes.

O rodapé mostra **DSP médio**: tempo de parede gasto na cadeia dividido pela duração do áudio gerado; não é CPU total e não inclui conversão de taxa/I/O. O máximo por bloco também inclui eventuais interrupções do escalonador. São pistas de diagnóstico, não prova isolada da causa de um corte. Faltas/descartes crescentes são registrados junto à correção de relógios e contagem de frames de entrada/saída a cada 10 s no log local. Uma reserva maior não corrige clipping ou fechamento do gate.

## Tank-G USB em 44,1 kHz e fones em 48 kHz

Selecione a entrada **Microfone (2- USB-Audio)** e qualquer saída disponível, inclusive uma de **48 kHz**. A versão 0.5 converte automaticamente:

`entrada física → taxa do DSP/modelo → saída física`

O app preserva o mix format do Windows de cada endpoint; não muda formatos do sistema. Para NAMs com `sample_rate`, usa a taxa declarada. Para NAMs antigos sem essa informação e para o Drive básico, usa **48 kHz**. Os IRs continuam sendo adaptados pelo motor nativo. A compatibilidade de modelos continua limitada às arquiteturas suportadas pelo NAM Core incluído.

A conversão própria usa FIR sinc com janela Blackman, 64 taps, tabela de 256 fases interpoladas e memória limitada, pré-alocada. Existe filtragem antialias; isso pode alterar a resposta próximo ao limite da banda. O caminho de entrada ajusta suavemente a razão até ±2000 ppm para compensar relógios físicos diferentes, inclusive quando ambos dizem 48 kHz. A saída estéreo mantém o mesmo relógio para L/R. Há uma reserva inicial de frames para evitar iniciar o DSP com a fila vazia. Esses filtros, a reserva e o bloco DSP acrescentam atraso; **a latência total não foi medida**. Usar os fones da mesma interface ainda costuma simplificar o caminho.

Essa conversão só afeta o monitor do GuitarDSP. O BandLab continua selecionando a entrada física por conta própria. Se o USB da pedaleira já entregar áudio processado, o app não consegue transformá-lo em dry: configure a saída USB da pedaleira conforme as opções reais do equipamento. Não existe integração com formatos proprietários Tank-G.

## Noise gate

Clique **ATIVAR / BYPASS** no cartão **NOISE GATE**. O LED indica se está ativado. Ajustes ficam no último timbre e nos presets, e podem ser alterados com o monitor rodando.

* **Threshold**: −90 a −15 dBFS, padrão −55. Quanto mais alto (mais próximo de zero), maior o sinal exigido para abrir. Comece em −55 e suba enquanto não toca, até o ruído fechar. Se notas fracas ou sustain sumirem, abaixe o Threshold.
* **Release**: constante de tempo de fechamento de 30 a 1000 ms, padrão 150. Valores maiores preservam mais sustain, mas deixam o ruído desaparecer mais lentamente. Não é uma contagem até silêncio absoluto.
* **ABERTO / FECHANDO / FECHADO** e redução em dB mostram a atenuação aplicada. São indicadores aproximados pela envoltória; não medem o ruído ambiente.

O detector recebe a entrada dry **antes de Gain/Input**. A atenuação é aplicada **depois do AMP e antes de phaser/tremolo/chorus/delay/reverb**, para silenciar também ruído produzido pelo modelo e preservar as caudas dos efeitos. Na 0.7.1 a caixa/IR fica sempre após o reverb; seu cartão e o do gate acompanham a ordem real. Ataque de 1 ms, retenção de 40 ms, histerese de 6 dB e seguidor de pico com decaimento de 10 ms. Não há lookahead no gate: transientes extremamente curtos podem ser atenuados pela abertura. Desligado, o gate é neutro; AMP/CAB bypass não o desligam. O afinador continua recebendo dry, independente do gate. Presets anteriores carregam com gate desligado.

É um gate próprio do GuitarDSP, sem copiar algoritmo ou compatibilidade proprietária da Tank-G. Não remove chiado enquanto você toca nem resolve clipping/ruído elétrico da entrada.

## Monitor interrompido

Foi reproduzido `Index was outside the bounds of the array (0x80131508)` no buffer circular do chorus. Um índice fracionário negativo, ao ser somado ao tamanho do buffer em precisão float, podia arredondar para um índice igual ao tamanho do array. Isso também acontecia com o chorus desligado, pois os históricos são mantidos ativos. O cálculo de posição e sua volta circular agora usam precisão double.

Além disso, um atraso no sinal de evento WASAPI não encerra mais o monitor por si só: o trabalhador também consulta captura e espaço de reprodução a cada timeout de 1–5 ms, conforme os períodos reais. Um dispositivo invalidado/desconectado ainda pode encerrar a sessão; ausência real de progresso por 10 s gera uma mensagem específica. O app não tenta trocar de saída nem reconectar automaticamente.

Expanda **Diagnóstico do driver e biblioteca**. Erros completos e eventos de início/parada ficam em `%LOCALAPPDATA%\GuitarDSP\Logs\audio-AAAAMMDD.log` (ou na pasta indicada por `GUITARDSP_DATA_DIR`). Os logs contêm configurações de áudio e nomes dos arquivos de timbre, sem áudio gravado. Escrita ocorre na thread de controle, fora do processamento. Uma falha ao escrever o log não interrompe o monitor.

Referências das APIs consultadas: [captura compartilhada e esvaziamento dos pacotes](https://learn.microsoft.com/en-us/windows/win32/coreaudio/capturing-a-stream), [GetNextPacketSize](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudiocaptureclient-getnextpacketsize), [WASAPI e invalidação do dispositivo](https://learn.microsoft.com/en-us/windows/win32/coreaudio/wasapi). Resultados e limites dos ensaios estão em [VALIDATION.md](VALIDATION.md).
