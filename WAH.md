# Wah por tecla — GuitarDSP 0.10

O **WAH · CLASSIC** é um efeito próprio inspirado na varredura de um wah clássico, como o [Cry Baby GCB95](https://www.jimdunlop.com/cry-baby-standard-wah/). Usa filtro digital ressonante e não reproduz o circuito analógico, indutor, ganho, saturação ou resposta exata de uma unidade Dunlop. Não há vínculo com a marca, código de firmware ou presets proprietários.

## Tocar

1. Inicie o monitor e marque **ON** no cartão WAH.
2. Segure **W**: o filtro vai da frequência HEEL para TOE no tempo SUBIDA.
3. Solte: ele retorna no tempo RETORNO e volta ao sinal direto. Repita os toques para fazer o movimento “wah-wah”.

Enquanto a tecla fica segurada, o filtro permanece na posição TOE. **Alternar** mantém o comando ligado até o próximo toque. O botão SEGURAR/ALTERNAR aceita mouse e o LED vermelho indica o comando acionado. Subida/Retorno continuam acontecendo no áudio mesmo quando o LED muda, como no pitch.

A tecla é local ao GuitarDSP e pode ser trocada entre Espaço, F1–F12 e A–Z. Pitch e wah usam teclas diferentes; o seletor de um exclui a tecla do outro. O padrão é Espaço para pitch e W para wah. Se uma configuração antiga já usava W para pitch, ela é preservada e o wah recebe F2. Os dois efeitos podem ser usados simultaneamente.

Campos de texto, seletores e combinações Ctrl/Alt/Windows mantêm o uso normal. Repetição automática não alterna o efeito. Trocar de janela, parar o monitor, desligar o wah, carregar preset ou mudar as teclas libera o acionamento; perda de captura do mouse também libera o botão. Não existe atalho global ou suporte novo a pedal de expressão/MIDI nesta versão.

## Controles

| Knob | Função | Faixa / padrão |
|---|---|---|
| HEEL | Frequência mais grave do movimento | 150–700 Hz / 350 Hz |
| TOE | Frequência mais aguda | 1000–3500 Hz / 2200 Hz |
| Q | Ressonância/intensidade do pico | 1–8 / 4,5 |
| SUBIDA | Tempo da posição atual até TOE ao acionar | 10–2000 ms / 180 ms |
| RETORNO | Tempo da posição atual até HEEL ao liberar | 10–2000 ms / 250 ms |
| MIX | Mistura do wah com o sinal direto | 0–100% / 100% |

Experimento de partida: HEEL 350, TOE 2200, Q 4,5, Subida 120–180 ms, Retorno 180–250 ms. Q maior estreita o pico e aumenta sua ênfase; isso também pode empurrar o AMP para mais distorção. Para movimentos lentos, aumente Subida/Retorno. A faixa de HEEL é sempre abaixo de TOE, sem combinações invertidas.

O [manual oficial](https://www.jimdunlop.com/content/manuals/GCB95.pdf) descreve o movimento do pedal físico e suas próprias especificações. Aqui a tecla combina acionamento e movimento, conforme o funcionamento solicitado para o aplicativo; não é o mesmo mecanismo de chave e rocker do hardware.

## Cadeia e comportamento

**Compressor → Pitch → Wah → Filter Lab → Gain → AMP/EQ/Volume → Gate → Phaser → Tremolo → Chorus → Delay → Reverb → CAB → Master.** O wah fica antes da distorção do amp. O afinador e o detector do gate continuam lendo a entrada dry original. Wah desligado, armado sem acionamento ou Mix 0 preservam o caminho direto após as transições; retorno é seguido de crossfade de até 5 ms para o dry.

O filtro usa varredura logarítmica, bandpass TPT e suavização de parâmetros. O pico cresce com √Q, uma escolha do algoritmo próprio. Coeficientes são atualizados a cada oito amostras. Não há FFT, lookahead, janela ou buffer de atraso adicionados pelo wah; filtros ainda alteram fase e isso não significa latência física total zero. Não foi medida latência de ida/volta.

Parâmetros e ON ficam no timbre/preset. Teclas e modos momentâneo/alternar ficam nas preferências do aplicativo. Comandos pressionados e latches ativos não são salvos. Presets antigos carregam com wah desligado, mantendo os efeitos anteriores. O TonePack Vol.1 permanece igual.

O layout continua responsivo, agora com 46 knobs. Em meia tela há novas linhas e rolagem vertical. Resultados técnicos e limites em VALIDATION.md; uso da interface em LAYOUT.md.
