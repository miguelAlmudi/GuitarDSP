# Presets, filtros e teclas — GuitarDSP 0.15

## Filtrar por tipo

No topo, marque **Limpo**, **Overdrive / Crunch**, **Distorção**, **Multi / versátil**, **Fuzz** e/ou **Sem tipo**. Os tipos marcados são combinados: Limpo + Distorção mostra esses dois grupos. **Multi** é um grupo separado para presets classificados em mais de um tipo, não um contador de efeitos. Um clean com chorus/reverb continua Limpo. Marque Multi para incluir, por exemplo, modelos descritos como clean/crunch.

**Todos** mostra a biblioteca inteira; **Nenhum** permite começar uma seleção do zero. Sem resultados, o menu e as setas não carregam nada. Os filtros ficam salvos e são aplicados às setas e aos botões ◀/▶. Filtrar não altera o som atual: se o preset tocando não estiver na seleção, o cabeçalho informa **FORA DO FILTRO**. A próxima seta carrega o primeiro/último resultado visível, sem pular um item.

## Definir a categoria ao salvar

Ao lado do nome há um seletor: **Auto · pelo AMP**, Limpo, Overdrive/Crunch, Distorção, Multi/versátil, Fuzz ou Sem tipo. Escolha e clique **Salvar**. Auto usa a indicação editorial do modelo conhecido; um arquivo desconhecido permanece Sem tipo, mesmo que o nome contenha Clean/Metal ou uma banda. A categoria manual prevalece sobre a sugestão do AMP e não muda o áudio.

Mudar a categoria sem salvar marca o preset como EDITADO. Salvar um tipo oculto pelo filtro mantém o timbre ativo e mostra FORA DO FILTRO; não apaga o preset nem desmarca suas escolhas. As notas originais de uma receita são preservadas ao salvar por cima dela. Categorias descrevem intenção/uso: não são detecção automática da distorção da guitarra.

Os [16 presets de bandas](BAND-PRESETS.md) são instalados uma vez, junto dos 35 anteriores. Seus nomes, ajustes e exclusões pessoais são preservados.

Use **←** para carregar o preset anterior e **→** para carregar o próximo. Também há botões **◀ / ▶** no topo, sempre visíveis ao rolar o painel. O app carrega o timbre inteiro: AMP, IR, níveis, EQ, gate, efeitos e afinação digital; os knobs e botões acompanham os valores salvos.

## Ordem e uso

- A ordem é a mesma do menu de presets, por nome. Depois do último, volta ao primeiro; antes do primeiro, vai ao último. Para organizar seus timbres, salve nomes como `01 Clean`, `02 Crunch`, `03 Solo`.
- Um toque troca um preset. Segurar uma seta não percorre a lista repetidamente. Durante um carregamento, o app bloqueia outra troca.
- As setas funcionam **somente com o GuitarDSP em primeiro plano**, fora de campos de texto, listas e knobs, sem Ctrl/Alt/Shift. Ao editar um knob, continuam ajustando seu valor. Feche afinador/diagnóstico para usar o atalho. Se estiver com um campo focado, clique num botão do topo ou use diretamente ◀/▶.
- Selecionar um nome no menu continua exigindo **Carregar**. Os botões e as setas já carregam diretamente.

O cabeçalho mostra o número e o nome do preset ativo. Alterar um controle acrescenta **EDITADO**: a alteração fica no timbre atual, mas não substitui o preset salvo. Para guardar, use **Salvar** antes de trocar. A troca carrega os valores do destino e descarta os ajustes não salvos do timbre anterior.

Ao reabrir, o último timbre é preservado. O app recupera a seleção do preset se os valores ainda corresponderem ao salvo; caso contrário, mostra **TIMBRE PERSONALIZADO**. Presets antigos recebem os padrões existentes sem regravação dos seus timbres. As teclas pessoais de Pitch/Drop/Wah não mudam ao trocar; os acionamentos transitórios são liberados.

## Com o monitor ligado

**Só parâmetros:** se AMP, IR e perfil de resposta da afinação digital forem os mesmos, o app envia os controles juntos à sessão atual. Não aplica cada knob separadamente durante a atualização do painel. As caudas/históricos já existentes continuam no motor.

**Outro AMP, IR ou perfil Qualidade/Rápida:** o app para seu monitor, aplica o preset, prepara o motor e retoma automaticamente usando os mesmos dispositivos, canal, período e reserva. **Há uma pausa de carregamento; a troca não é instantânea nem sem interrupção.** O tempo não foi medido como latência física. Não é preciso clicar em Iniciar a cada preset.

WASAPI continua compartilhado. A troca não altera a entrada do BandLab ou o mixer do Windows, nem cria driver virtual. Mantenha o monitor da pista do BandLab desligado. A coexistência depende do driver e do navegador.

Arquivo ausente/controle inválido é rejeitado antes de parar a sessão atual. Se um modelo existente falhar ao abrir, o app tenta restaurar o timbre anterior e retomar o monitor. Caso a restauração também falhe, deixa o monitor parado e informa o erro. Fechar a janela durante uma troca aguarda sua conclusão antes da limpeza final.

## Build e verificação

`Build.ps1 -SkipNative` usa as duas DLLs da distribuição. Teste específico sem hardware:

```powershell
dotnet run --project tests/GuitarDsp.Tests -c Release -- --presets-only
```

O smoke WPF normal (`--smoke-test`, com `GUITARDSP_DATA_DIR` isolado) não inicia áudio. O teste adicional optativo `GUITARDSP_UI_PRESET_AUDIO=1` requer IDs em `GUITARDSP_TEST_INPUT_ID` e `GUITARDSP_TEST_OUTPUT_ID`; usa somente presets mudos e um segundo capturador/reprodutor compartilhado, sem salvar áudio. Informe um caminho curto de dados isolados para o NAM, e o relatório em `GUITARDSP_UI_PRESET_AUDIO_REPORT`.

Resultados e limites em [VALIDATION.md](VALIDATION.md). Nenhuma nova dependência ou alteração no pack/algoritmos DSP foi introduzida.
