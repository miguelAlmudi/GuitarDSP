# GuitarDSP 0.19 • Controles e envio ao BandLab

## Atribuir um controle

Ative Pitch Up, Pitch Drop ou Wah. Clique no botão que mostra a tecla atual e pressione a nova tecla, botão de controle ou nota MIDI. Para cancelar, clique no mesmo botão. Espaço, D e W continuam como padrões. Atalhos são salvos localmente, fora dos presets. Cada pedal usa um controle diferente. Alt esquerdo, AltGr e Enter são aceitos. O Windows pode reservar teclas e combinações. O aplicativo recebe apenas o que o sistema encaminha à janela principal. Atalhos ficam suspensos na edição de texto e nas listas. Mantenha o painel principal em foco para tocar.

Em **Segurar**, um botão aciona o efeito enquanto estiver pressionado. **Alternar** liga ou desliga a cada toque. Ao perder o foco, o painel solta os efeitos. Com o mouse, o botão Segurar continua disponível.

## PS4 e expressão

Conecte o controle antes de aprender e deixe os eixos em repouso. O app usa os dispositivos expostos pelo Windows como joystick WinMM. Confira em joy.cpl se os botões e eixos respondem. A disponibilidade de gatilhos separados depende do driver. Há suporte a até 32 botões, direcional POV e seis eixos por controle. Um pedal precisa aparecer como teclado, joystick ou MIDI através de uma interface compatível.

Para controlar o Wah gradualmente, desmarque **Alternar**, clique com o **botão direito** na atribuição e mova o gatilho ou pedal até passar de um terço do curso. Volte ao repouso antes de tocar. Assim o app ignora botões que o gatilho também envie. O mesmo vale para o intervalo de Pitch Up e Drop. Um eixo centrado pode ser usado em direções separadas. Em repouso o efeito é liberado. Notas MIDI funcionam como botões e mensagens Control Change (por exemplo CC11) enviam valores de 0 a 127. Em Alternar, o eixo funciona como chave. Ao aprender, as portas MIDI disponíveis podem ser abertas brevemente. Se o Windows trocar a numeração do dispositivo ou a porta estiver ocupada, feche o outro aplicativo que estiver usando a porta e refaça a atribuição.

## Gravar a guitarra com efeitos

1. Instale o [VB-CABLE oficial](https://vb-audio.com/Cable/) e reinicie o Windows para concluir. Mantenha o áudio padrão do Windows e do navegador nos fones.
2. Com o monitor parado, clique em Atualizar. Selecione a entrada física e os fones USB como saída principal. Marque **2ª SAÍDA · WET** e escolha **CABLE Input**. Inicie o monitor.
3. No BandLab, use uma pista Voice/Audio com entrada **CABLE Output**, canais 1 + 2, monitor da pista desligado e sem novo simulador de amplificador. Permita o microfone no navegador. Para voltar a gravar dry, selecione a entrada física na pista.
4. Grave alguns segundos e confira o alinhamento com a backing track. A monitoração direta da interface pode duplicar o dry. Deixe-a desligada se estiver ouvindo a guitarra duas vezes.

A cópia é estéreo após o Master, incluindo Mudo e silêncio do afinador. Loops e backing tracks não são reenviados. O caminho para os fones continua direto pelo DSP. A cópia para gravação usa fila independente com alvo mínimo de 25 ms e conversão entre taxas com ajuste de relógio. Pode ser necessário alinhar a gravação no BandLab. Se houver faltas ou descartes, confira os dispositivos e o formato. Uma falha nessa saída não deve parar a guitarra. O envio vem desligado e o aplicativo não instala drivers automaticamente.
