# Recorder / looper de quatro pistas — 0.18.1

Abra **RECORDER** no topo do GuitarDSP. A janela é independente do pedalboard: pode ficar aberta ou ser fechada sem apagar as pistas ou interromper sua reprodução.

## Gravar uma base e solar

1. Selecione entrada/saída, escolha o timbre da base e inicie o monitor. Desative MUDO e o silêncio do afinador.
2. Na pista 1, clique **Gravar**, toque a base e clique **Finalizar**. Ela começa a tocar automaticamente com Loop habilitado. A primeira gravação define o ciclo.
3. Troque o preset no pedalboard e toque o solo. O som da base já foi gravado: continua com o timbre anterior. Trocar AMP/IR pode pausar brevemente a guitarra durante o carregamento; a saída do looper permanece aberta.
4. Para acrescentar outra camada, grave numa pista vazia. Com **Sincronizar novas pistas** marcado, ela aguarda a próxima volta e grava exatamente um ciclo. Ao terminar, as pistas tocam juntas. É possível gravar uma pista por vez, até quatro no total.

Finalizar antes do fim de uma gravação sincronizada completa o restante do ciclo com silêncio. Desmarque a sincronização para gravar uma pista de duração independente. Não há metrônomo ou quantização musical: a primeira base precisa ser encerrada no tempo pelo músico. A captura usa uma pequena reserva de 512 amostras; não há compensação calibrada da latência física.

Cada pista oferece Play, Pausar, Loop, Mudo e Volume. Desmarcar Loop toca uma passagem. **Tocar todas** reinicia as pistas juntas; **Parar todas** encerra a gravação e para a base, preservando o áudio. Para substituir uma pista, use **Limpar** e grave novamente. Não há overdub destrutivo nem desfazer.

O botão **Parar monitor** do painel para a guitarra e finaliza uma gravação em andamento, mas as pistas prontas continuam tocando. Use **Parar todas** no recorder para parar também a base. Fechar o aplicativo encerra tudo e pede confirmação se houver áudio não salvo ou gravação em andamento.

## O que é gravado

A gravação captura somente a guitarra WET no final do processamento, incluindo AMP, CAB, efeitos e níveis atuais. As outras pistas não são regravadas. Os loops são misturados à saída por um reprodutor WASAPI compartilhado separado e não passam novamente pelo preset escolhido para o solo.

O Volume do looper é independente do Master/MUDO da guitarra. O mixer das quatro pistas tem suavização de volume, pequenas rampas nas emendas e limite de amplitude; ele não limita a soma final com a guitarra e outros aplicativos no mixer do Windows. Comece com volumes baixos. O indicador de limite de mix conta amostras que ultrapassaram o limite do looper, não clipping medido na interface.

O BandLab continua podendo abrir a mesma entrada física em modo compartilhado, com o monitor da pista desligado, conforme suporte do driver/navegador. A gravação do recorder não cria dispositivo virtual nem transforma a entrada dry do BandLab em wet.

## Salvar e recuperar

- **Salvar sessão** cria um `.gdloop` com as quatro pistas separadas, taxa, ciclo, volumes, mutes e opções Loop. **Abrir sessão** recupera esses dados; pressione Play para tocar. **Nova sessão** esvazia o recorder após confirmação quando necessária.
- **WAV** numa pista exporta o áudio WET capturado, sem aplicar o volume/mute posteriores do looper.
- **Exportar mix WAV** aplica os volumes, mutes, master e emendas do mixer e exporta uma passagem com a duração da pista mais longa. Pistas curtas repetem se Loop estiver marcado. Não inclui a guitarra tocada ao vivo nem calcula o mínimo múltiplo comum das durações.
- Os WAVs são estéreo IEEE float de 32 bits. Os arquivos são escritos fora da thread de áudio. Finalize a gravação antes de salvar/abrir/exportar. A reprodução pode continuar durante o salvamento.

**Não há salvamento automático das gravações.** Os presets do pedalboard continuam salvos separadamente e não contêm os loops. Guarde a sessão antes de sair; exportar apenas o mix não preserva as pistas separadas. Os arquivos de sessão são ZIPs próprios com metadados e quatro WAVs, com validação de formato e limites ao abrir.

## Limites e desempenho

Até **60 segundos por pista**, com término automático no limite. Quatro buffers estéreo são reservados ao abrir o recorder: aproximadamente **88 MiB a 48 kHz**, além do aplicativo; salvar/carregar usa memória temporária adicional. O recorder não é inicializado enquanto não for aberto.

Uma sessão acompanha a taxa real da saída escolhida, entre 8 e 96 kHz. A partir da **0.18.1**, sessões vazias, pistas existentes e sessões abertas em outra taxa são adaptadas automaticamente ao preparar a saída. O app consulta o dispositivo novamente, mesmo se o menu estiver desatualizado. Não é preciso mudar a taxa no Windows nem apagar as gravações para combinar 44,1 e 48 kHz.

A conversão usa o filtro FIR do aplicativo, fora da thread de áudio, preservando duração, afinação, estéreo, ciclo, volumes, mutes e Loop, com arredondamento de até uma amostra nos comprimentos/posições. Mantém quais pistas estavam tocando; a troca de taxa interrompe brevemente a base enquanto converte e reabre a saída. Durante a conversão os controles de gravação/arquivos ficam bloqueados, sem inserir conversor permanente na reprodução ou no monitor. Usa memória temporária para uma segunda sessão; as pistas originais só são substituídas depois de concluir a conversão. Contadores de captura/mix são reiniciados na nova instância. Salve novamente para guardar a sessão na nova taxa.

Se a saída estiver desconectada ou indisponível, a janela continua acessível e informa o erro; as pistas existentes podem ser salvas/exportadas. Reconecte a saída, selecione-a e tente Play ou reinicie o monitor. Se mudar o formato no Windows com o monitor já aberto, pare e inicie o monitor para reabrir seus fluxos na nova taxa.

A cópia opcional de captura usa fila limitada sem espera; captura e reprodução não gravam em disco, não fazem alocações gerenciadas por bloco nem bloqueiam esperando a interface gráfica. Isso não adiciona uma fila ao percurso de monitoramento da guitarra. O looper tem seu próprio fluxo compartilhado e custo de mixagem. A janela mostra faltas/descartes na captura; esses contadores não medem todos os possíveis cortes do driver. Exportar/carregar pode gerar trabalho de CPU e coleta de memória fora da thread de áudio.

Uma interrupção do monitor ou troca de preset durante a gravação finaliza a pista atual; para obter uma base contínua, escolha o timbre antes de gravar. Não há MIDI/pedal externo, ajuste de BPM, time-stretch, importação de WAV avulso ou sincronização com o transporte do BandLab nesta versão. A precisão musical e a latência física precisam ser avaliadas com sua interface. Resultados dos testes: [VALIDATION.md](VALIDATION.md).
