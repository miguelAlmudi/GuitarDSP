# Interface responsiva — GuitarDSP 0.12

A janela agora reorganiza os componentes pela largura disponível. Não reduz o pedalboard inteiro para caber: os 50 knobs mantêm tamanho e texto legíveis, com mais espaço entre eles e entre os cartões.

## Tela cheia e meia tela

Em uma janela larga, Compressor, Afinação Digital, Pitch Up, Pitch Drop, Wah e Filter Lab ficam juntos, seguidos do AMP, dos efeitos e da caixa final. Ao encaixar em metade da tela, os cartões passam para novas linhas, os controles do AMP podem ocupar mais de uma linha e os campos de áudio/presets também se reorganizam. A ordem continua sendo Compressor → Afinação Digital → Pitch Up → Pitch Drop → Wah → Filter Lab → AMP → Gate → Phaser → Tremolo → Chorus → Delay → Reverb → CAB.

Quando a altura não comporta todos os grupos, aparece **somente rolagem vertical**. A caixa, os medidores e os presets continuam acessíveis ao rolar. Iniciar/Parar, Afinador, Diagnóstico e o estado do monitor e o mostrador de processamento ficam fixos no topo. O redimensionamento reaproveita os mesmos controles: não recarrega modelos, reinicia áudio ou zera valores.

A janela permite largura mínima de 520 DIP do Windows. O novo mostrador e os módulos adicionais podem exigir rolagem também em tela cheia; em meia tela a rolagem é parte do layout, para preservar o tamanho dos controles. A quantidade de linhas depende também da escala do Windows e da altura útil.

## Ajustar e navegar

- Arraste um knob para cima/baixo ou use as setas para ajustar.
- Clique no knob antes de usar a roda para alterar seu valor. Sobre um knob sem foco, a roda rola o painel e mantém o timbre intacto.
- Shift faz ajuste fino; PageUp/PageDown usam passos maiores; Home/End levam aos limites; duplo clique restaura o padrão.
- Os campos de modelo, IR, status e contadores mantêm tooltip com o texto completo.

Chorus, delay e reverb continuam em knobs: Speed/Depth/Mix, Time/Repeat/Mix e Decay/Mix, respectivamente. Todos os efeitos, faixas e presets anteriores são preservados. Controles indisponíveis no modelo/modo continuam desabilitados.

O wah tem tecla, botão, modo Alternar e LED próprios; veja [WAH.md](WAH.md).

O LED vermelho do pitch acende enquanto o comando está acionado por tecla/mouse ou modo Alternar. Ele indica o acionamento, não uma medição do processamento; os tempos de Subida e Retorno continuam independentes. O atalho permanece local ao GuitarDSP.

## Afinador e diagnóstico

Os painéis se ajustam à largura da janela e reorganizam seus campos. Se necessário, têm rolagem própria. Só um fica aberto por vez. Feche pelo botão, pelo comando superior ou por Esc. Afinar em silêncio continua temporário e restaura o Mudo anterior.

## Verificação

Foram exercitadas janelas externas de 1920×1040, 960×1040, 683×728 e 560×728 no ambiente WPF usado. Os ensaios conferem cartões sem sobreposição, 50 knobs sem escala ou cortes, rolagem até o último preset, ausência de rolagem horizontal, campos sobrepostos adaptados, LED/atalho do pitch, UI Automation, preservação de parâmetros e identidade dos controles após redimensionar em tempo real. É uma verificação em tamanhos lógicos de janela; não um teste físico de todos os monitores/DPI.

A 0.10 acrescenta o filtro wah ao motor; drivers, modelos e IRs continuam iguais. O formato de presets aceita o novo campo opcional, mantendo os anteriores. Resultados detalhados em VALIDATION.md; controles de som em PEDALS.md.
