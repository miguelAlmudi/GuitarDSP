# Áudio e noise gate — versão 0.5.1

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
