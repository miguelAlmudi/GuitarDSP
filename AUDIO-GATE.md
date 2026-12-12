# Áudio e noise gate — versão 0.5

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

O detector recebe a entrada dry **antes de Gain/Input**. A atenuação é aplicada **depois do AMP/CAB e antes de chorus/delay/reverb**, para silenciar também ruído produzido pelo modelo e preservar as caudas dos efeitos. Ataque de 1 ms, retenção de 40 ms, histerese de 6 dB e seguidor de pico com decaimento de 10 ms. Não há lookahead no gate: transientes extremamente curtos podem ser atenuados pela abertura. Desligado, o gate é neutro; AMP/CAB bypass não o desligam. O afinador continua recebendo dry, independente do gate. Presets anteriores carregam com gate desligado.

É um gate próprio do GuitarDSP, sem copiar algoritmo ou compatibilidade proprietária da Tank-G. Não remove chiado enquanto você toca nem resolve clipping/ruído elétrico da entrada.

## Monitor interrompido

Foi reproduzido `Index was outside the bounds of the array (0x80131508)` no buffer circular do chorus. Um índice fracionário negativo, ao ser somado ao tamanho do buffer em precisão float, podia arredondar para um índice igual ao tamanho do array. Isso também acontecia com o chorus desligado, pois os históricos são mantidos ativos. O cálculo de posição e sua volta circular agora usam precisão double.

Além disso, um atraso no sinal de evento WASAPI não encerra mais o monitor por si só: o trabalhador também consulta captura e espaço de reprodução a cada timeout de 1–10 ms, conforme os períodos reais. Um dispositivo invalidado/desconectado ainda pode encerrar a sessão; ausência real de progresso por 10 s gera uma mensagem específica. O app não tenta trocar de saída nem reconectar automaticamente.

Expanda **Diagnóstico do driver e biblioteca**. Erros completos e eventos de início/parada ficam em `%LOCALAPPDATA%\GuitarDSP\Logs\audio-AAAAMMDD.log` (ou na pasta indicada por `GUITARDSP_DATA_DIR`). Os logs contêm configurações de áudio e nomes dos arquivos de timbre, sem áudio gravado. Escrita ocorre na thread de controle, fora do processamento. Uma falha ao escrever o log não interrompe o monitor.

Referências das APIs consultadas: [captura compartilhada e esvaziamento dos pacotes](https://learn.microsoft.com/en-us/windows/win32/coreaudio/capturing-a-stream), [GetNextPacketSize](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudiocaptureclient-getnextpacketsize), [WASAPI e invalidação do dispositivo](https://learn.microsoft.com/en-us/windows/win32/coreaudio/wasapi). Resultados e limites dos ensaios estão em [VALIDATION.md](VALIDATION.md).
