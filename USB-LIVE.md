# USB e resposta ao vivo — 0.16

## Como experimentar

1. Pare o monitor. Em **Entrada**, escolha a interface que recebe a guitarra; em **Saída**, escolha o USB onde seus fones estão conectados. Pode ser a Teyun Q12 ou a Tank-G. **Saída da mesma interface** é apenas um atalho opcional: seleciona uma correspondência única no GuitarDSP, sem alterar o dispositivo padrão do Windows. Entrada e saída diferentes continuam permitidas.
2. Experimente **Resposta dos efeitos → Ao vivo · experimental**. Inicie o monitor e compare com a opção desligada. Ela vale para todos os presets e fica nas preferências de áudio; o perfil Qualidade/Rápida de cada preset permanece salvo. Para comparar, pare o monitor antes de mudar. Comece com Master baixo, pois a textura e os picos do pitch podem mudar.
3. Mantenha **Mínimo do driver**. O painel consulta os períodos suportados; depois de iniciar, o campo verde informa o período efetivo. Solicitar 128 frames não obriga um driver com mínimo de 480 a trabalhar em 128.
4. **Reserva do app**: 10 ms é o padrão de proteção. Se já usa 0 ms com estabilidade, pode comparar nessa configuração. Se os contadores de saída esvaziada, faltas ou descartes crescerem, pare e aumente a reserva. O novo modo não reduz a proteção das filas nem impõe uma reserva diferente à sua configuração.
5. No BandLab, selecione a mesma entrada física e deixe a monitoração da pista desligada. Ele continua recebendo o sinal que a interface fornece; o GuitarDSP processa sua própria captura compartilhada. Se a Tank-G já enviar efeitos pelo USB, esse sinal não será dry por ação do aplicativo. Para OBS, mantenha sua captura de áudio já configurada.

## O que mudou no processamento

**Pitch/Drop/Afinação:** no modo Ao vivo, uma única análise de 4096 amostras a 48 kHz atende os três módulos. A síntese permanece em 512 amostras/hop 256, mas reconstrói uma região mais recente, com âncora em 7/8 da análise. Incluindo a automação de 16 amostras, o buffering de referência passa a **783 amostras / 16,31 ms a 48 kHz**. Sem Ao vivo: Up/Drop continuam em 1295 / 26,98 ms; afinação Qualidade em 2319 / 48,31 ms, e Rápida em 1295 / 26,98 ms. O modo é fixo durante cada sessão. Com os efeitos em repouso, após o retorno/fade, o caminho dry não conserva o atraso do pitch. Mixes parciais podem continuar usando quatro vozes alinhadas.

Essa referência não significa que todo ataque aparecerá exatamente 16,31 ms depois. Nos seis sinais de ataque sintéticos usados no teste (82,41/440 Hz, −4/−2/+12 semitons), o pico RMS foi antecipado: **26,71–28,33 ms → 16,77–21,19 ms**. É uma comparação do algoritmo em software; driver, conversores, filas e IR acrescentam seus próprios efeitos. Notas graves, transientes e acordes podem mudar de textura, nível e definição. Não há preservação de formantes nem separação das cordas.

**Subida, Descida e Retorno** de Pitch/Drop/Wah continuam controlando a velocidade musical do pedal. Por exemplo, Subida em 180 ms faz o intervalo chegar gradualmente ao destino em 180 ms; Ao vivo não ignora esse ajuste. Para acionamento mais imediato, experimente valores menores nesses knobs. Isso é separado do buffering do áudio. Chorus, Delay e Reverb continuam com seus tempos e mixes, incluindo o caminho dry imediato desses módulos.

**Filter Lab:** os filtros de envelope não usam uma janela de pitch nem uma fila adicional de blocos. No modo Ao vivo, o ataque da envoltória passa de 2 para 0,5 ms e há uma suavização de movimento de 2 ms, em vez das duas etapas de 8 ms. O teste de degrau de amplitude no áudio de saída atingiu o critério de acomodação em **47,81 → 15,08 ms**; isso mede a reação musical do filtro, não transporte do áudio. Velocidade de LFO/Step, profundidade, mix e release continuam com seus significados musicais. MonoSynth inicia na primeira estimativa válida e acompanha mudanças mais rapidamente, mas continua monofônico/experimental e precisa observar ciclos da nota; acordes não são identificados de forma confiável.

**Sem Ao vivo**, os perfis anteriores e a suavização anterior são preservados. Não houve alteração no NAM, IR, resampling, exclusividade do dispositivo ou planejamento das filas de entrada/saída. A DLL de pitch agora usa ABI 3; extraia o aplicativo completo, sem misturar DLLs de versões diferentes.

## O que USB permite concluir

A consulta local em 18/12/2026 encontrou **USBAudio2.0** (2 entradas/2 saídas) e **3- USB Audio Device** (1 entrada/2 saídas), em 48 kHz. Para ambas, a API retornou mínimo/padrão/máximo de **480 frames / 10 ms**, passo 480. Os nomes genéricos do driver não identificam a marca por si só. A saída física escolhida precisa corresponder a onde os fones estão conectados.

Usar USB não elimina o buffering de um pitch. Usar entrada e saída da mesma interface evita trocar de equipamento no percurso, mas não garante por si só uma latência menor; o driver e o caminho físico precisam ser medidos. O aplicativo continua usando WASAPI compartilhado, sem instalar ASIO ou driver virtual.

Se ouvir duas guitarras, use **MUDO** no GuitarDSP como diagnóstico: se ainda ouvir a guitarra, há também outro caminho de monitoração. Revise os controles da interface e a monitoração do BandLab. Não é necessário modificar o Windows ou instalar software para esse teste.

## Testes reproduzíveis

- Compilar: `./Build.ps1 -ToolchainDir <pasta-do-w64devkit>`; com as DLLs desta versão já prontas, `./Build.ps1 -SkipNative`.
- Regressão: `dotnet run --project tests/GuitarDsp.Tests -c Release`.
- Resposta sintética: acrescente `-- --live-only`.
- Perfil offline de execução: acrescente `-- --live-profile`; gera `validation/v0.16-effects-profile.csv`, sem abrir dispositivos. Tempo de execução não é atraso físico.
- Consulta dos drivers, sem iniciar áudio: `-- --audio-only --devices`.
- Ensaio compartilhado mudo: variáveis `GUITARDSP_TEST_INPUT`, `GUITARDSP_TEST_OUTPUT`, `GUITARDSP_TEST_LIVE_RESPONSE=1`, `GUITARDSP_TEST_PEDALS=1`, `GUITARDSP_TEST_PITCH_MODE=all`, `GUITARDSP_TEST_PARTIAL_MIX=1`, `GUITARDSP_TEST_RESERVE=0` ou `10`, e `GUITARDSP_TEST_SECONDS=10`; executar `-- --audio-only --audio-smoke`. O teste abre outra captura/reprodução compartilhadas, mantém a saída muda e não salva áudio. Não substitui uma sessão no BandLab real nem um teste físico de ida e volta.

Resultados e limitações observadas em [VALIDATION.md](VALIDATION.md).

Referências: [períodos compartilhados do Windows](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient3-getsharedmodeengineperiod), [seleção de entrada no BandLab](https://help.bandlab.com/hc/en-us/articles/115002960114-Connecting-Instruments-and-Microphones). O recurso de cabo/loopback para gravar wet em outra entrada ficou fora desta alteração, conforme solicitado.
