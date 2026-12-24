# GuitarDSP 0.19 — Windows x64

[Guia de controles, expressão e segunda saída para BandLab](CONTROLES-E-BANDLAB.md). Clique na tecla do pedal para aprender outro controle ou use o botão direito para um eixo ou MIDI CC. O envio WET opcional requer um destino de áudio separado, como o VB-CABLE.

A **0.18.1** corrige o bloqueio do recorder quando a sessão estava em 48 kHz e a saída em outra taxa. Consulta a taxa atual do dispositivo, adapta automaticamente sessões vazias ou gravadas e preserva duração, afinação, estéreo e controles das pistas. A conversão acontece uma vez, fora da thread de áudio, ao preparar a saída; não acrescenta conversão contínua à guitarra. Trocar a taxa pode pausar brevemente a base. Se o dispositivo falhar, a janela permanece acessível para salvar a sessão. Guia: [RECORDER.md](RECORDER.md).

A **0.18** acrescenta **RECORDER / LOOPER de quatro pistas** em janela própria: grave a guitarra com o timbre atual, reproduza em loop, troque o preset e toque por cima. Novas pistas podem seguir o ciclo da primeira base. Volume/mute/loop por pista, sessão local `.gdloop` e exportação WAV por pista ou mix. Até 60 segundos por pista; fechamento da janela mantém a base tocando. O reprodutor compartilhado separado continua durante as recargas de preset. Guia: [RECORDER.md](RECORDER.md). A latência física e a precisão musical precisam de teste com sua interface.

A **0.17** troca os dropdowns de AMP, Caixa/IR e Presets por seletores maiores com **categorias, busca, ícones vetoriais e detalhes de origem/licença**. A janela se adapta à largura; confirme para aplicar ou cancele para manter a escolha anterior. Os filtros de presets e a navegação por setas continuam valendo. Acrescenta **10 NAMs de alto ganho, 6 Match IRs e 10 presets HG**: total de **45 NAMs, 40 IRs e 61 presets**. Match IR não atesta uma caixa física e não cria distorção. O motor de áudio e a opção Ao vivo da 0.16 foram preservados. Guia: [LIBRARY.md](LIBRARY.md); resultados: [VALIDATION.md](VALIDATION.md).

A **0.16** acrescenta **Resposta dos efeitos → Ao vivo · experimental**, escolhida com o monitor parado. Pitch Up/Drop/Afinação compartilham síntese mais recente: referência de 16,31 ms a 48 kHz, contra 26,98/48,31 ms dos perfis anteriores. O Filter Lab também responde mais rápido ao ataque. O modo pode alterar textura, picos e definição; fica desligado inicialmente e não regrava o perfil dos presets. O painel consulta o período suportado pelo driver e oferece um atalho opcional para a saída da mesma interface. Q12 e Tank-G USB continuam utilizáveis em modo compartilhado com o BandLab. Não foi instalado driver ou alterado o planejamento das filas. Guia: [USB-LIVE.md](USB-LIVE.md); medições de software e limites: [VALIDATION.md](VALIDATION.md). **Latência física total não medida.**

A **0.15** acrescenta checkboxes para exibir **Limpo, Overdrive/Crunch, Distorção, Multi/versátil, Fuzz e Sem tipo**. Os filtros ficam salvos e também limitam a navegação por setas. Filtrar não muda o timbre em uso; um preset oculto fica identificado como fora do filtro. Ao salvar, você pode definir a categoria ou manter Auto, baseada no modelo conhecido.

Inclui **16 receitas inspiradas em Metallica, Pantera, Green Day, Offspring, Nirvana, AC DC, Alice in Chains e Linkin Park**, com clean/crunch/ritmo/solo conforme a coleção. São pontos de partida próprios, não presets oficiais ou capturas dos artistas. A biblioteca passa a **51 presets**, com os mesmos 35 NAMs e 34 IRs. Instalação única preserva presets pessoais e exclusões. Guias: [BAND-PRESETS.md](BAND-PRESETS.md) e [PRESETS.md](PRESETS.md).

A **0.14** permite carregar presets com **← / →** ou pelos botões **◀ / ▶** no topo. O painel inteiro acompanha o timbre; o cabeçalho mostra o preset ativo e indica ajustes não salvos. A navegação segue a ordem do menu e é circular. Funciona também com o monitor ligado: controles compatíveis são aplicados juntos; outro AMP/IR ou perfil de afinação recarrega e retoma o monitor automaticamente, **com pausa de carregamento**. Atalhos locais preservam a edição de campos/listas/knobs. Guia em [PRESETS.md](PRESETS.md).

A **0.13.1** acrescenta **Resposta: Rápida · EXP** na Afinação Digital. Ela mantém a análise longa e reconstrói uma região posterior, reduzindo o buffering de referência de 48,3 para **27,0 ms a 48 kHz**. Nos ataques sintéticos testados, o pico respondeu 21–26 ms antes; isso não mede a latência física. O modo **Qualidade**, igual ao da 0.13, continua padrão para preservar presets antigos. Pare o monitor, escolha a resposta e inicie novamente. Rápida pode alterar mais o timbre/ataques, embora tenha preservado as notas e o acorde grave dos testes. Veja [TUNING-DROP.md](TUNING-DROP.md) e [VALIDATION.md](VALIDATION.md).

A **0.13** separa captura/entrega do cálculo DSP, redistribui a reserva para áudio wet preparado e usa um rack compartilhado de afinação/Up/Drop. A síntese central curta reduz o buffering de referência a **27,0 ms no Up/Drop** e **48,3 ms com afinação a 48 kHz**; os três juntos compartilham 48,3 ms, em vez de somar três janelas. O teste sintético de ataque e a metodologia estão em [AUDIO-PERFORMANCE.md](AUDIO-PERFORMANCE.md). **Isso não é latência física medida.** O WASAPI continua compartilhado para coexistir com outro capturador/reprodutor, como o BandLab.

O aplicativo requer as DLLs **GuitarDsp.Native.dll e GuitarDsp.Pitch.dll**, ambas incluídas no ZIP. Extraia em uma pasta nova; seus presets locais são preservados. A biblioteca inclui 45 NAMs, 40 IRs e 61 presets, sem mudanças nos arquivos do pack. Não misture a DLL de pitch desta versão (ABI 3) com executáveis antigos.

A versão **0.12** acrescenta **Pitch Drop** com tecla própria (D por padrão), LED, segurar/alternar, intervalo de −24 a 0 semitons e tempos de descida/retorno. A **Afinação Digital** transpõe o sinal wet continuamente: escolha a afinação física e uma saída compatível, como E → C padrão ou Drop D → Drop C. Uma entrada mono não separa as cordas: E padrão → Drop D/C não é uma conversão suportada. A entrada dry do BandLab continua independente, conforme a configuração da sua interface.

Os esvaziamentos detectados na 0.12 motivaram a nova entrega separada; os resultados de estabilidade desta revisão estão em [VALIDATION.md](VALIDATION.md). A afinação continua experimental quanto à qualidade perceptual, e a entrada mono não separa cordas.

O mostrador fixo conta **14 módulos possíveis**, mede DSP recente/pico por bloco e mostra as filas e o buffering compartilhado dos pitches em uso. CPU, filas e janela de análise são informações diferentes; **latência total física não medida**. Guia de uso e limites: [TUNING-DROP.md](TUNING-DROP.md).

A versão **0.11** identifica o uso sugerido nos menus de AMP, IR e presets: **Clean**, **Overdrive / Crunch**, **Distorção**, **Fuzz** ou combinações. Os IRs usam o prefixo **Sug.**, pois uma resposta de caixa não produz distorção sozinha. A biblioteca inclui **35 NAMs, 34 IRs e 35 presets**: mais 10 capturas de amplificadores e 10 variações de IR. Os 10 presets novos são instalados separadamente, preservando os antigos, os seus ajustes e as exclusões. Arquivos externos sem classificação verificada mostram **Não classificado**. Guia, fontes e limites em [TONES.md](TONES.md).

A versão **0.10.1** reduz a margem fixa da entrada e entrega a saída em pacotes pequenos, com alvo de preenchimento calculado e proteção para processamento/agendamento lento. Prepara o DSP antes de abrir os fluxos e mantém os relógios sincronizados sem déficit permanente de fila. Preserva a reserva escolhida, taxas diferentes e WASAPI compartilhado para usar outro gravador/reprodutor junto. Comece com a reserva de 10 ms; 0 ms exige mais regularidade do sistema. A redução em simulação não equivale a latência física medida. Detalhes e testes em [AUDIO-GATE.md](AUDIO-GATE.md) e [VALIDATION.md](VALIDATION.md).

[Wah por tecla](WAH.md) · [Interface responsiva](LAYOUT.md) · [Pitch, Filter Lab e novos pedais](PEDALS.md) · [Áudio 44,1/48 kHz e noise gate](AUDIO-GATE.md) · [Afinador e afinações](TUNER.md) · [Potenciômetros e controles do AMP](AMP-CONTROLS.md) · [Timbres e efeitos incluídos](TONES.md) · [Resultados dos testes](VALIDATION.md)

![Interface do GuitarDSP](GuitarDSP-interface.png)

![Seletor de presets com categorias](GuitarDSP-library.png)

![Recorder com quatro pistas sintéticas de demonstração](GuitarDSP-recorder.png)

Monitor de guitarra independente: entrada física → detector dry do gate / conversão de taxa → Compressor → Afinação digital → Pitch up → Pitch drop → Wah → Filter Lab → Gain → AMP NAM/drive básico → EQ do app → Volume → atenuação do gate → Phaser → Tremolo → Chorus → Delay → Reverb → CAB IR → Master → saída física. O CAB fica sempre no final dos efeitos; a interface segue essa mesma ordem. BandLab abre a mesma entrada para gravar dry e reproduz sua backing track pelo mixer do Windows. O recorder opcional grava a guitarra WET e reproduz bases pela mesma saída física. O GuitarDSP não cria dispositivo de áudio e pode enviar o wet separadamente para um cabo virtual.

A versão **0.10** inclui WAH · CLASSIC antes do AMP, com tecla local independente (W por padrão), modos segurar/alternar, botão de mouse e LED vermelho. HEEL/TOE, Q, Subida, Retorno e Mix ficam no preset. Pitch e wah podem ser acionados juntos; os seletores evitam teclas iguais e preservam a preferência antiga do pitch. Filtro próprio inspirado em wahs clássicos, sem alegar réplica do circuito Cry Baby. Guia em [WAH.md](WAH.md).

A versão **0.9** reorganiza os grupos e os knobs pela largura real da janela, com mais espaçamento. Em meia tela, os componentes passam para novas linhas e ficam acessíveis por rolagem vertical, mantendo seu tamanho. Iniciar/Parar permanece no topo. Modelos, valores, presets e LED são preservados ao redimensionar. A roda rola o painel quando o knob não tem foco; clique nele para ajustar pela roda. Guia em [LAYOUT.md](LAYOUT.md).

A versão **0.8.1** acrescenta um LED vermelho no Pitch: aceso durante o acionamento por tecla/mouse ou alternância, apagado em repouso/bypass. O pitch e o restante do áudio mantêm o mesmo funcionamento.

A versão **0.8** reorganiza os controles como um pedalboard compacto: 40 potenciômetros visíveis na mesma tela, com chorus/delay/reverb em knobs, pedais agrupados, escala automática ao redimensionar e painéis de afinador/diagnóstico sobre a interface. Nenhum efeito ou parâmetro foi removido; biblioteca e presets continuam compatíveis. Veja [LAYOUT.md](LAYOUT.md).

A versão **0.7.1** fixa a caixa após todos os pedais, move seu cartão para depois de Chorus/Delay/Reverb e remove o seletor de ordem. Presets antigos usam a cadeia fixa ao carregar, preservando seus outros parâmetros. O gate aparece depois do AMP, como no processamento.

A versão **0.7** acrescenta pitch de −24 a +24 semitons com tecla local configurável (Espaço por padrão), tempos independentes de subida/retorno, oito filtros/synths originais no Filter Lab, compressor, phaser e tremolo/pan. A tecla não é global e se libera ao trocar de janela. Os efeitos são próprios, sem algoritmos/presets proprietários da FM4 ou UltraRig. O pitch é experimental: a janela de 2048 amostras corresponde a ~43 ms em 48 kHz e pode alterar ataques/acordes; não foi medida latência total. Guia e exemplos em [PEDALS.md](PEDALS.md).

A versão 0.6 inclui **TonePack Vol.1: 25 NAMs, 24 IRs e 25 presets de partida**. Os arquivos aparecem nos dropdowns ao abrir; os presets `PACK 01` a `PACK 25` são acrescentados uma única vez sem substituir seus timbres. Há Marshall, Orange via Axe-Fx II, ENGL, Mesa de origem LT não detalhada, Friedman, Peavey, Laney, Sovtek, Magnatone, Ceriatone, Splawn, Driftwood e Bugera. Cinco NAMs e sete IRs são experimentais próprios, claramente identificados. O guia [TONES.md](TONES.md) separa fontes, licenças, tipos de arquivo e links de Meteoro/profissionais para download pessoal. Os arquivos de terceiros não foram rebatizados como capturas oficiais.

A versão 0.5.1 reduz o custo de processamento dos NAMs com Tanh usando uma API real do NAM Core, acrescenta a **Reserva do app** (0/10/20/40/80 ms) e mostra o período efetivamente aceito pelo driver na tela principal. Comece em 10 ms; para investigar cortes, experimente 20 ms. A reserva aumenta o atraso e não altera o período WASAPI. A DLL foi atualizada para ABI 2: **extraia o pacote inteiro**, sem misturar arquivos de versões anteriores. Detalhes e resultados em [AUDIO-GATE.md](AUDIO-GATE.md) e [VALIDATION.md](VALIDATION.md).

A versão 0.5 corrige a interrupção `Index was outside the bounds of the array` no buffer circular do chorus, permite entrada e saída com taxas diferentes (inclusive Tank-G USB em 44,1 kHz com saída em 48 kHz), acrescenta conversão automática com correção de relógios e noise gate com botão, Threshold e Release. O gate monitora o dry e atenua antes dos efeitos de tempo, preservando suas caudas. Eventos WASAPI atrasados têm consulta periódica de recuperação, e erros ficam registrados na pasta local de logs. Veja [AUDIO-GATE.md](AUDIO-GATE.md).

A versão 0.4 inclui afinador monofônico no sinal dry, com nota/oitava, frequência, cents, direção de ajuste e 16 opções: Padrão, Drop D/C#/C/B/A, Eb/D/C standard, Double Drop D, DADGAD, Open G/D, sete cordas B/Drop A e cromático. Clique **AFINADOR**, escolha o alvo e inicie o monitor. **Afinar em silêncio** silencia temporariamente só o monitor do app e restaura o Mudo anterior ao fechar. Para grandes mudanças de afinação, selecione a corda manualmente. Ajuste as cordas nas tarraxas; o app não faz transposição automática.

A versão 0.3 acrescenta potenciômetros para Gain/Input, Bass, Mid, Treble, Presence, Depth, Bright, Sag, Volume e Master. Os controles são habilitados conforme a implementação: Bright/Sag somente no Drive básico; NAMs têm captura fixa com EQ/níveis adicionais do app, sem alegar os knobs originais do equipamento. Controles de AMP/EQ ficam apagados durante o bypass. Presets antigos recebem ajustes neutros. Arraste, use roda/setas ou dê duplo clique para restaurar o padrão.

A versão 0.2 acrescenta quatro modelos NAM (Fender Twin, Vox AC15, JCM2000 e 5150), quatro IRs Jester Dyne e efeitos estéreo próprios. Os timbres aparecem automaticamente nos dropdowns ao abrir; arquivos e presets pessoais são preservados. Os NAMs antigos do pacote não declaram taxa de treino e foram testados em **48 kHz**. Veja [TONES.md](TONES.md) para fontes, licenças e ajustes de partida. Os efeitos ficam desligados ao carregar presets 0.1.

## Executar

Na distribuição pronta `GuitarDSP-win-x64`, extraia **a pasta inteira** e abra `GuitarDSP.exe`. Instale o [.NET Desktop Runtime 10 x64](https://dotnet.microsoft.com/download/dotnet/10.0) se solicitado. Não precisa de Visual Studio para usar a distribuição. A DLL nativa e `assets/` devem ficar junto do app. O executável é de desenvolvimento, sem assinatura digital e sem instalador.

1. Conecte a guitarra a uma entrada **instrument/Hi-Z** de uma interface. Selecione essa entrada física, o canal correto e a saída dos seus fones no app. Prefira entrada e saída da mesma interface.
2. As taxas de entrada e saída **podem ser diferentes**. Não é necessário mudar a Tank-G de 44,1 para 48 kHz. O app converte a entrada para a taxa declarada do NAM e depois para a saída. Drive básico e NAMs sem taxa declarada usam 48 kHz internamente. Os dropdowns mostram o mix format atual de cada dispositivo no Windows.
3. Comece com `Drive básico · integrado` e `GuitarDSP-Cab-Demo`. O drive é um saturador simples; o IR é um filtro sintético próprio, não uma captura de caixa comercial. Master inicial −18 dB; mantenha volume dos fones baixo ao testar.
4. Deixe `Mínimo do driver`, clique em **INICIAR MONITOR** e toque. Aumente o Master gradualmente. AMP e CAB têm bypass separado; Gain e Master são independentes. `MUDO` zera a saída sem encerrar os streams. O botão principal para o monitor.
5. No BandLab, selecione a **mesma entrada física** para a pista e **desligue o monitoramento da pista**. Grave: o arquivo da pista continua dry; você ouve o wet do GuitarDSP junto da backing track. Desligue também o direct monitor da interface para evitar dry duplicado. Se o navegador pedir acesso ao microfone, permita para o BandLab.

Os dois aplicativos precisam usar dispositivos compartilháveis. Não use ASIO exclusivo, WASAPI exclusivo ou outro programa monopolizando a interface. A possibilidade de dois clientes capturarem depende do driver, do Windows e do navegador. O BandLab pode aplicar suas próprias configurações/processamentos; confira o dry gravado sem plugins. Não foi realizada uma sessão real de gravação no BandLab nesta entrega. O USB de uma pedaleira pode entregar sinal já processado: o app não consegue torná-lo dry. Confira as opções reais de roteamento da pedaleira.

## Buffer e latência

O app usa o **mix format real** de cada endpoint e eventos WASAPI em uma thread MTA dedicada, com tentativa de prioridade MMCSS `Pro Audio`. Consulta `IAudioClient3.GetSharedModeEnginePeriod`, respeita mínimo/máximo/passo e solicita um período válido via `InitializeSharedAudioStream`. `64/128/256/512 frames` são solicitações: por exemplo, um driver com mínimo de 480 frames não permite escolher 128. A solicitação é arredondada e limitada ao que foi reportado por cada endpoint. Entrada e saída podem receber períodos diferentes.

Se a inicialização de baixa latência falhar, o app recria o cliente em **WASAPI compartilhado padrão**, mostra o motivo e usa o buffer padrão fornecido pelo Windows. Não abre modo exclusivo automaticamente. Escolher um período maior só ajuda quando o driver oferece essa opção. Se mínimo e máximo forem iguais, os valores da lista não reduzem a latência.

Expanda **Diagnóstico do driver e biblioteca** para ver formatos, períodos aceitos, capacidade dos buffers e `StreamLatency` reportado. Esses valores **não são latência total medida**. A latência inclui conversores, driver, motor Windows, filas e processamento; o desempenho do AmpliTube não garante o mesmo resultado aqui, pois ele pode usar outro backend.

O seletor **Reserva do app** muda a quantidade adicional de áudio mantida na fila, mesmo quando o driver fixa o período. Padrão 10 ms; presets antigos de áudio recebem esse padrão. Aumente para 20/40 ms se necessário e compare o atraso ao tocar. A reserva não consegue compensar processamento sustentado mais lento que o áudio nem pausas arbitrariamente longas do sistema.

Contadores: `faltas` são frames substituídos por zero quando não havia entrada disponível; não incluem a espera inicial de preenchimento da fila. `descartes` indicam fila cheia (o áudio mais antigo é descartado para limitar atraso), `descontinuidades` vêm do driver e `clips` contam pares de amostras acima do limite de saída. `maior bloco DSP` é tempo de CPU observado por bloco, não latência de áudio. A fila permanece limitada. A conversão adaptativa compensa até ±2000 ppm de diferença entre relógios. Jitter, sobrecarga ou deriva fora dessa faixa ainda podem causar faltas/descartes. Eventos atrasados são atendidos por timeout periódico, sem parar o monitor apenas por falta de evento.

## Modelos, IRs e presets

* **+ NAM** aceita `.nam` mono de arquiteturas suportadas pelo NAM Core 0.6.2. Foram executados exemplos oficiais LSTM, WaveNet A1 e A2. Isso não garante todo arquivo NAM existente/futuro. Arquivos inválidos e modelos multicanal são recusados; limite de 64 MB. Um NAM sem `sample_rate` é executado a 48 kHz com aviso de taxa de treino desconhecida. Não há calibração automática em dBu ou normalização de loudness.
* **+ IR** aceita RIFF/WAVE mono ou estéreo PCM 16/24/32 bits ou IEEE float32, incluindo formatos extensíveis reconhecidos pelo motor. Até 1 segundo e 4 MB. O NAM Core usa convolução direta/FFT particionada automaticamente e adapta o IR à taxa de áudio. Não normaliza nem recorta a resposta. Para máxima previsibilidade, importe um IR já na taxa de processamento do modelo.
* Arquivos são **copiados**, verificados pelo motor e identificados por SHA-256; duplicatas de conteúdo não são copiadas de novo. Nomes Unicode são suportados. Importação em lote permite escolher vários arquivos. Se um arquivo falhar, os anteriores já importados permanecem na biblioteca.
* Pare o monitor para trocar modelo, IR, dispositivo, período ou carregar preset. Ganhos, bypasses e mudo funcionam durante o monitoramento. Ganhos têm suavização e há fade de 20 ms na abertura; os bypasses/mudo são comutações imediatas e podem gerar clique. Ambos os modelos continuam processando durante bypass para preservar o histórico.
* Digite um nome e clique **Salvar**. O mesmo nome substitui o preset. **Carregar** restaura timbre; **Excluir** remove apenas o preset. Biblioteca, última configuração e presets ficam em `%LOCALAPPDATA%\GuitarDSP` (`Models/`, `IRs/`, `state.json`). Salvamento usa arquivo temporário e backup `.bak`; JSON corrompido é preservado como `.corrupt-*`. Nenhuma sessão começa automaticamente ao abrir.
* `GUITARDSP_DATA_DIR` permite escolher outro diretório para dados (útil em testes). Presets referenciam os arquivos copiados; para migrar, copie toda essa pasta. Ausência de um arquivo é informada, sem carregar silenciosamente outro modelo para aquele preset.

O limiter de segurança é um **hard clamp em ±0,98**, não um limiter transparente. Se `clips` cresce, abaixe Gain/Master. Ele não detecta saturação que já ocorreu no conversor de entrada.

## Compilar

Pré-requisitos: Windows 10/11 x64, .NET **SDK 10 ou superior** (não apenas runtime), PowerShell 5.1+; para recompilar C++, Visual Studio 2022/2026 com **Desenvolvimento para desktop com C++**, Windows SDK e CMake/Ninja, ou [w64devkit 2.12.0 x64](https://github.com/skeeto/w64devkit/releases/tag/v2.12.0). Internet apenas para restaurar NuGet e obter toolchain, se necessário. Os fontes NAM/Eigen/json já estão em `vendor/`.

Na pasta do projeto:

```powershell
# Recompila tudo com CMake + Visual Studio
.\Build.ps1

# Ou com o w64devkit extraído em uma pasta à sua escolha
.\Build.ps1 -ToolchainDir C:\dev\w64devkit

# Usa a DLL x64 fornecida, compila .NET, testa e publica
.\Build.ps1 -SkipNative

# Distribuição maior que inclui o runtime .NET
.\Build.ps1 -SkipNative -SelfContained
```

Se a política local bloquear scripts, use uma política apenas para o processo, conforme as regras da sua máquina: `powershell -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1 -SkipNative`. Não é necessário executar como administrador.

Saída: `artifacts/GuitarDSP-win-x64/GuitarDSP.exe`. Solução `GuitarDSP.sln` também pode ser aberta no Visual Studio. Antes do primeiro build .NET, compile as DLLs ou preserve `native/bin/x64/Release/GuitarDsp.Native.dll` e `GuitarDsp.Pitch.dll` fornecidas. A ponte C exporta ABI 2, usa `float32`/cdecl e handles com destruição determinística via `SafeHandle`. Todos os componentes de áudio são x64.

Dependências fixadas: NAudio.Core/WASAPI **3.3.0** (NuGet), NAM Core **0.6.2** commit `c52bc01c510fefeb466b674a6f4441719f690177`, Eigen commit `bc3b39870ecb690a623a3f49149a358b95c5781d`. Ver [licenças e fontes](THIRD-PARTY-NOTICES.md). O comando de restore usa lockfiles. O build MSVC/CMake está fornecido, mas o binário entregue foi compilado e testado com MinGW-w64/GCC, pois a instalação local do Visual Studio estava incompleta.

## Testes

```powershell
.\Test.ps1

# Opcional: abre streams físicos, mas zera matematicamente toda saída e não salva áudio
.\Test.ps1 -AudioSmoke -InputMatch 'USB Audio Device' -OutputMatch 'USB Audio Device'
```

O segundo comando executa três ciclos de início/parada com NAM, IR e os três efeitos ativos, junto de outro cliente capturando a mesma entrada e outro reproduzindo silêncio na mesma saída. A saída do GuitarDSP é zerada. Não substitui teste no BandLab. Os nomes devem identificar os seus dispositivos.

Teste visual sem iniciar monitor: defina `GUITARDSP_DATA_DIR` para uma pasta de teste e rode `GuitarDSP.exe --smoke-test C:\caminho\interface.png`. Abra/feche normal e confira persistência, importação e controles. Veja [VALIDATION.md](VALIDATION.md) para os resultados desta entrega.

Para medir latência de verdade: faça loopback físico da saída para outra entrada, use um impulso conhecido, grave a referência e o retorno e compare a diferença em amostras, com volume adequado. Esse ensaio não foi executado. Para validar o objetivo final: reproduza a backing no BandLab, grave uma passagem com o monitor da pista desligado e compare a pista dry com o que ouviu wet; teste pelo menos 15 minutos sem crescimento dos contadores após o início.

## Organização e limites do MVP

`src/GuitarDsp.Core/Audio`: WASAPI, codecs PCM/float, negociação e fila; `Dsp`: cadeia e interoperabilidade NAM; `Storage`: importação/presets. `src/GuitarDsp.App`: WPF em português. `native`: ABI C e builds CMake/MSBuild. `tests`: testes numéricos e smoke tests. `tools/Generate-DemoIr.ps1`: reprodução do IR próprio.

Sem plugin VST/ASIO, driver virtual, roteamento wet para DAW, captura/treinamento NAM, arquivos Tank-G proprietários, gate, modelos NAM paramétricos, controle MIDI, troca contínua de modelos, recuperação automática de hotplug ou resampling assíncrono entre dispositivos. O reverb é algorítmico Room; não há IR de sala, tap tempo ou sincronização BPM. Desconexão/erro encerra o monitor com mensagem; reconecte, atualize e inicie de novo. Qualidade subjetiva, estabilidade longa e latência dependem de validação com sua guitarra e interface.
