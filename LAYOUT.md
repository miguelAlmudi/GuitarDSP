# Interface compacta — GuitarDSP 0.8.1

O pedalboard inteiro fica visível em uma tela, sem expandir cada efeito. O aplicativo abre maximizado e ajusta a escala do conjunto à área disponível ao redimensionar a janela. Os controles são vetoriais WPF; não é uma imagem estática nem uma nova cadeia de áudio.

## Organização

- Faixa superior: iniciar/parar, afinador, diagnóstico, estado do monitor e seleção de entrada/saída/canal/período/reserva.
- Primeira linha: Compressor → Pitch → Filter Lab, com os atalhos A Funk / B Wah / C Step / D Synth.
- Segunda linha: AMP/EQ/Volume e Gate, na ordem do processamento.
- Terceira linha: Phaser → Tremolo/Pan → Chorus → Delay → Reverb.
- Final: Caixa/IR, medidores dry/wet, Mudo e presets. A caixa continua fixa após o reverb.

Os 40 potenciômetros têm o mesmo gesto: arrastar para cima/baixo, roda do mouse ou setas. Shift faz ajuste fino; PageUp/PageDown fazem passos maiores; Home/End levam aos limites; duplo clique restaura o valor padrão. O nome, o valor e a unidade continuam visíveis. Controles indisponíveis no modelo/modo continuam desabilitados. Os botões ON e caixas de seleção mantêm o bypass de cada efeito.

Chorus, delay e reverb agora têm potenciômetros, preservando os parâmetros anteriores:

| Efeito | Controles |
|---|---|
| Chorus | Speed em Hz, Depth em ms e Mix em % |
| Delay | Time em ms, Repeat (feedback) em % e Mix em % |
| Reverb Room | Decay em segundos e Mix em % |

Depth do chorus mostra décimos de milissegundo; os valores fracionários não se perdem na apresentação. Tempos, faixas, valores padrão e formato dos presets continuam compatíveis. Os ajustes feitos nos novos knobs chegam ao mesmo motor de efeitos da 0.7.1. Nenhum efeito foi removido.

O **LED vermelho do Pitch** acende enquanto o comando está acionado pela tecla ou pelo botão. No modo Alternar, fica aceso até o próximo toque. Soltar o comando, desligar o efeito, trocar de janela, parar o monitor ou carregar um preset apaga o LED. Ele indica o acionamento; Subida/Retorno continuam sendo processados com os tempos definidos.

## Afinador, diagnóstico e textos completos

**AFINADOR** abre o painel sobre o pedalboard; **DIAGNÓSTICO** mostra os detalhes do driver e a pasta da biblioteca em outro painel. Só um aparece por vez. Feche pelo botão, pelo mesmo comando superior ou por **Esc**. A afinação em silêncio continua temporária e restaura o estado de Mudo ao fechar.

Descrições longas de modelos, nomes dos dispositivos, estado e contadores têm tooltip para leitura completa. Os contadores e a carga DSP continuam atualizados no rodapé; o texto da carga não é uma medida de CPU total ou latência. O atalho do pitch permanece local, configurável e liberado ao trocar de janela.

## Validação

Smoke WPF em perfis de teste separados, janelas externas 1920×1040, 1366×728 e 1100×620 pixels lógicos de WPF no ambiente usado. As duas primeiras deixam espaço para a barra de tarefas em telas de 1920×1080 e 1366×768. Foram verificadas as áreas visíveis reais da janela, a posição dos 40 knobs, ausência de sliders no pedalboard e de controles fora dos limites, acesso por UI Automation aos oito knobs de chorus/delay/reverb, persistência, teclado do pitch, afinador e diagnóstico. A última janela verifica o ajuste para uma área menor; não é um ensaio em todos os monitores/DPI do Windows.

A interface mantém WASAPI compartilhado, modelos, IRs, efeitos, presets e licenças existentes. O aplicativo não modifica as configurações de som do Windows. Resultados detalhados em VALIDATION.md e guias de som em PEDALS.md.
