# Potenciômetros — GuitarDSP 0.3

O painel do amplificador tem dez potenciômetros com escala visual 0–10, ponteiro, iluminação e leitura numérica. Os controles de nível/EQ mostram o valor real em dB; o centro dos cinco controles de EQ é 0 dB. Arraste verticalmente, use a roda do mouse ou as setas. Shift permite ajuste fino. Page Up/Down faz passos maiores, Home/End vão aos limites e duplo clique restaura o valor padrão. Master volta a −18 dB; os demais voltam a zero. O painel também expõe os valores a leitores de tela/UI Automation.

## O que cada controle faz

| Controle | Função no GuitarDSP | Intervalo |
|---|---|---|
| Gain / Input | Ajuste de entrada antes do modelo; continua como trim quando o AMP está em bypass | −24 a +36 dB |
| Bass | EQ do app, graves em torno de 120 Hz | −12 a +12 dB |
| Mid | EQ do app, médios em 750 Hz | −12 a +12 dB |
| Treble | EQ do app, agudos a partir de 2,5 kHz | −12 a +12 dB |
| Presence | EQ do app, shelf de brilho em 4,2 kHz | −9 a +9 dB |
| Depth | EQ do app, graves profundos em 70 Hz | −9 a +9 dB |
| Bright | No Drive básico: shelf de até +6 dB antes da saturação | 0–10 |
| Sag | No Drive básico: redução dinâmica de drive baseada na envoltória | 0–10 |
| Volume | Nível após AMP/EQ, antes da caixa e efeitos; 0 dB é neutro | −24 a +12 dB |
| Master | Volume final do monitor, depois dos efeitos | −60 a +6 dB |

O desenho é inspirado em painéis de amplificadores, sem copiar marcas ou equipamentos. Bright e Sag são recursos do algoritmo **Drive básico**; Sag não é uma simulação elétrica de uma fonte de alimentação. Presence/Depth não recriam os circuitos de feedback/resonance de um amplificador real. Volume não acrescenta saturação de power amp.

## Seleção e habilitação

| Situação | EQ Bass/Mid/Treble/Presence/Depth | Bright/Sag | Volume | Gain/Input e Master |
|---|---|---|---|---|
| Drive básico | Ativos quando o EQ do app está ligado | Ativos | Ativo | Ativos |
| Modelo NAM | Ativos como EQ **do app** | Apagados, sem ação | Ativo como nível **do app** | Ativos como ajustes de nível |
| EQ do GuitarDSP desligado | Apagados; retornam suavemente ao som neutro | Dependem do tipo de AMP | Ativo | Ativos |
| BYPASS AMP | Apagados, sem ação | Apagados, sem ação | Apagado, sem ação | Ativos |

Um `.nam` comum é uma captura de ajustes fixos. O motor NAM Core 0.6.2 utilizado pelo app não oferece uma API de knobs paramétricos para esses arquivos. Portanto, o GuitarDSP não tenta deduzir controles originais pelo nome Fender/Marshall/Vox/5150. A mesma captura pode representar um amp, pedal ou cadeia com vários aparelhos. O aviso **CAPTURA NAM FIXA** no painel explica a distinção; os tooltips detalham cada controle.

Referências: [headers do NAM Core 0.6.2](https://github.com/sdatkinson/NeuralAmpModelerCore/blob/v0.6.2/NAM/dsp.h) e [discussão upstream de NAM condicional](https://github.com/sdatkinson/neural-amp-modeler/issues/694). Não foi implementado suporte a `.pnam` ou a forks de modelos paramétricos.

## Presets e som

Todos os novos valores são salvos nos presets e na última configuração. Presets 0.1/0.2 sem a seção Amp usam EQ neutro, Bright/Sag em zero e Volume em 0 dB; Gain, Master e efeitos anteriores são preservados. Mudar de modelo não apaga os valores: controles indisponíveis ficam apagados e são ignorados pelo áudio. Ao voltar ao Drive básico, Bright/Sag voltam a atuar com seus valores anteriores.

**Zerar EQ** centraliza Bass/Mid/Treble/Presence/Depth sem alterar Gain, Volume, Master ou os efeitos. O checkbox **EQ do GuitarDSP** permite comparar com a captura sem essa equalização. A cadeia é: **Gain/Input → AMP (Bright/Sag apenas no Drive básico) → EQ do app → Volume → Gate → Phaser → Tremolo → Chorus → Delay → Reverb → CAB → Master**.

O EQ usa filtros com estado e suavização de ganho, sem acrescentar um bloco de espera. Isso não significa latência total zero: não houve medição de round-trip. Ganhos de EQ somados podem elevar o nível e acionar o clamp de saída; confira os medidores e reduza Volume/Master se necessário. A resposta numérica dos controles foi testada, mas o timbre precisa ser conferido tocando sua guitarra.
