# Timbres gratuitos e efeitos — GuitarDSP 0.2

A nova distribuição já inclui quatro `.nam` e quatro IRs `.wav`. Ao abrir, o app verifica os hashes e copia os arquivos para a biblioteca local; aparecem automaticamente nos menus **Amplificador** e **Caixa / IR**. Não há cadastro nem download durante o uso. Seus arquivos importados e presets anteriores permanecem na biblioteca. Pare o monitor para trocar AMP/CAB e ative os efeitos enquanto toca.

## Seleção incluída

| Menu de amplificador | Uso inicial sugerido | Autor |
|---|---|---|
| Fender Twin clean | Base limpa / arpejos | Tim R |
| Vox AC15 Top Boost | Base brilhante / crunch leve | Phillipe P |
| Marshall JCM2000 crunch | Rock / base com drive | Tim R |
| 5150 high gain | Riffs com bastante distorção | Helga B |

São capturas comunitárias, com o som e os ajustes registrados pelo autor; Gain altera o nível que entra no modelo e não recria os knobs do amplificador original. Esses modelos antigos **não incluem sample_rate no arquivo**. Carga e processamento foram testados em **48.000 Hz**; não foi feita comparação com o hardware original nem avaliação auditiva. Configure entrada e saída em 48 kHz para testar essa seleção e confira o timbre. Arquivos com caixa já capturada podem precisar de **BYPASS CAB**; evite aplicar uma segunda caixa nesses casos.

Fonte e licença dos modelos: [NAM_models, revisão fixada](https://github.com/pelennor2170/NAM_models/tree/944ca6718581c60cc5365586d2f378d740e181f3), **GPL-3.0**, conforme README/COPYING do repositório. Os `.nam` originais acompanham o projeto com nomes locais simplificados, sem alterar pesos ou acrescentar metadados de taxa de treino.

| Menu de IR | Origem |
|---|---|
| Jester Brutal 4x12 — Patch 1 | Brutal Pack, patch 1; microfone único |
| Jester Brutal 4x12 — Patch 2 | Brutal Pack, patch 2; outra resposta |
| Jester Brutal 4x12 — Blend 6 | Brutal Pack, patch 6; blend de microfones |
| Jester Emerald 4x12 — Patch 1 | Emerald Pack; resposta vintage, sala seca |

Autor: **Bastian Karschewski / Jester Dyne Productions**. Áudio sob **CC0-1.0**, via [espelho com origem e licença por arquivo](https://github.com/SeanSnaider/BellyDSP/blob/6100f85509d9cb4f4e352b0f6551c9857bd09c85/content/manifest.json). Downloads originais: [Brutal Pack](https://www.jester-dyne-productions.com/brutal-ir-pack/) e [Emerald Pack](https://www.jester-dyne-productions.com/emerald-ir-pack/). O espelho forneceu os WAVs de 48 kHz com limite de 1 s e fade final onde necessário. O GuitarDSP só mudou os nomes. Detalhes por arquivo, URLs e SHA-256 estão em `assets/factory/manifest.json`; textos de licença em `assets/factory/licenses/`.

Você também pode importar os arquivos desse diretório no GuitarDSP 0.1 usando **+ NAM / + IR**. Para outros downloads, prefira AMP sem caixa embutida e WAV mono/estéreo de até 1 s. Confira a licença de cada arquivo antes de redistribuir. A extensão `.nam` sozinha não garante compatibilidade; o app informa os erros do motor.

## Chorus, delay e reverb

Cadeia fixa na versão 0.3: **Gain → AMP → EQ do app → Volume → CAB → Chorus → Delay → Reverb → Master**. Os efeitos trabalham somente no monitor wet; o fluxo dry que o BandLab abre continua independente. Cada efeito tem ativação e Mix. Tudo fica salvo no preset e na última configuração, com efeitos desligados para presets da versão 0.1. Veja [os potenciômetros](AMP-CONTROLS.md) para os novos controles do amplificador.

* **Chorus:** delay curto modulado, com LFOs em fases diferentes em L/R. Velocidade 0,1–5 Hz, profundidade 0,1–8 ms, Mix até 70%. Comece com 0,8 Hz / 3 ms / 20% sobre o clean.
* **Delay:** repetições estéreo independentes, de 40–1200 ms; feedback de 0–85% e Mix até 70%. Comece com 350 ms / 30% / 20%. Não há tap tempo nem sincronização ao BPM. Mudanças no tempo têm suavização e podem produzir variação de afinação nas repetições.
* **Reverb Room:** algoritmo próprio de filtros comb e allpass em estéreo. Cauda aproximada 0,3–6 s, Mix até 70%. Comece com 1,8 s / 15%. Não é um IR de sala nem uma reprodução de pedal específico; a duração é um controle de decaimento, não medição acústica.

O caminho dry dos efeitos não espera um bloco extra. Chorus/delay/reverb adicionam caminhos wet atrasados por definição; isso não é uma medição da latência total do app. Mix e vários parâmetros têm suavização de 20 ms; estados/caudas continuam evoluindo em bypass e são descartados ao parar. Ativar, ajustar ou desligar um efeito não precisa reiniciar o monitor. O consumo de CPU aumenta com os efeitos; o painel de diagnóstico continua mostrando o maior tempo de bloco DSP.

Sugestões de partida, sem afirmar equivalência com equipamentos reais:

| Som | AMP / CAB | Efeitos |
|---|---|---|
| Clean aberto | Fender Twin / Emerald Patch 1 | Chorus 20%, Reverb 15% |
| Rock | JCM2000 / Brutal Patch 2 | Reverb 10%, demais desligados |
| Solo | JCM2000 / Brutal Blend 6 | Delay 350 ms, 30% feedback, Mix 20%; Reverb 12% |
| Riff pesado | 5150 / Brutal Patch 1 | Comece sem efeitos |

Comece com Gain 0 dB e Master −18 dB. Ajuste pelo ouvido; nenhum ajuste foi validado como timbre final e os níveis variam entre capturas. Salve suas combinações com nomes próprios em **Presets locais**.
