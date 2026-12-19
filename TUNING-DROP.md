# Pitch Drop, afinação digital e mostrador — 0.16

Na 0.16, **Áudio compartilhado → Resposta dos efeitos → Ao vivo · experimental** substitui temporariamente os perfis abaixo por uma síntese mais recente compartilhada entre Up/Drop/Afinação. Referência: 16,31 ms a 48 kHz; não é latência física total medida. A opção fica nas preferências de áudio e preserva a escolha Qualidade/Rápida do preset. Pare o monitor para ligar/desligar. Pode alterar textura, picos e ataques. Detalhes e instruções USB: [USB-LIVE.md](USB-LIVE.md). Sem essa opção, os perfis descritos abaixo continuam funcionando como antes.

## Pitch Drop

Ligue **04 PITCH DROP**. Segure **D** (padrão) ou o botão **SEGURAR**; solte para voltar. **Alternar** mantém o efeito após o toque e desliga no próximo. A tecla é configurável e só funciona nesta janela, fora de campos de texto/listas e sem Ctrl/Alt/Shift. Up, Drop e Wah têm teclas diferentes; os seletores impedem conflitos. Preferências antigas preservam seus atalhos e escolhem uma tecla livre para Drop.

**Intervalo:** −24 a 0 semitons. **Descida:** 10–2000 ms até o intervalo; **Retorno:** 10–2000 ms para o tom original; **Mix:** mistura dry/transposto. O LED vermelho acompanha o acionamento; o áudio ainda pode estar retornando depois que ele apaga. Trocar janela, desligar o efeito, parar o monitor, carregar preset ou mudar a tecla libera o acionamento. As velocidades/intervalo/mix ficam no preset; as teclas ficam nas preferências locais; o gesto nunca é salvo.

O pitch anterior mantém sua faixa e comportamento para compatibilidade. O aplicativo usa o rack compartilhado de análise longa/síntese curta descrito em AUDIO-PERFORMANCE.md, sem algoritmo de fabricante nem preservação de formantes. Acordes e ataques podem sofrer alterações; quedas grandes podem soar artificiais.

## Afinação Digital

1. Em **AFINAÇÃO FÍSICA DA GUITARRA**, selecione como suas cordas estão afinadas de verdade. O padrão inicial é E standard; isso não é detectado automaticamente.
2. Em **AFINAÇÃO QUE VOCÊ VAI OUVIR**, escolha a transposição disponível e ligue o módulo. É contínuo, sem precisar manter uma tecla pressionada.
3. Com o monitor parado, escolha **RESPOSTA**: **Qualidade** mantém o processamento da 0.13 e é o padrão dos presets antigos. **Rápida · EXP** reduz o buffering de referência de 48,3 para **27,0 ms a 48 kHz**, preservando a janela de análise longa. Pode alterar mais o timbre, ataques e acordes; compare com sua guitarra. O seletor fica bloqueado durante o monitor para não mudar o atraso no meio de uma nota. Pare, troque e inicie novamente. A resposta escolhida fica no preset.
4. A transposição altera apenas a cadeia wet do app. O afinador analisa a captura original, e o BandLab pode gravar a mesma entrada dry com o monitor da pista desligado. Se o equipamento já envia áudio processado pelo USB, o app não consegue desfazer esse processamento.

| Afinação física | Opções de saída compatíveis (exemplos) | Intervalo |
|---|---|---|
| E standard | Eb standard, D standard, C standard | −1, −2, −4 st |
| Drop D | Drop C#, Drop C, Drop B, Drop A | −1, −2, −3, −5 st |
| Drop C | Drop D | +2 st |

Também é possível manter a mesma afinação (0 st, dry sem janela adicional) ou escolher outras famílias do catálogo quando os intervalos de todas as cordas coincidirem. A seleção física vai no preset e precisa corresponder à guitarra usada para aquele preset.

**E standard → Drop D ou Drop C exige mudar notas de cordas diferentes por intervalos diferentes.** Uma entrada mono comum mistura as cordas e não fornece identificação confiável de cada uma. Esta implementação faz transposição uniforme e não oferece essa conversão; por isso os destinos incompatíveis não aparecem. Para Drop D → Drop C, a guitarra precisa estar fisicamente em Drop D antes; enquanto toca, as tarraxas permanecem como estão. Os nomes D standard e Drop D têm afinações distintas.

## Efeitos ligados, custo e atraso

O cabeçalho permanece visível ao rolar o board e mostra:

* **Efeitos ligados / 14:** afinação digital, compressor, up, drop, wah, Filter Lab, AMP, gate, phaser, tremolo, chorus, delay, reverb e CAB. Pedais armados contam sem estar pressionados, e mix zero ainda conta. EQ pertence ao AMP; o afinador não entra na contagem. CAB sem IR não conta. A quantidade não estima CPU: NAMs e IRs têm custos diferentes e mantêm histórico em bypass.
* **DSP recente / orçamento:** duração medida da cadeia DSP por bloco de 128 amostras, suavizada por 0,5 s, e o pico da sessão. A 48 kHz, o bloco representa 2,67 ms de áudio. A barra fica amarela a 65% e vermelha a 85%, com aviso de pouca margem. Mede tempo de execução, não CPU total nem driver/conversão de taxa. O tempo de execução não deve ser somado às filas como atraso fixo. Picos e agendamento também podem causar cortes mesmo com média baixa.
* **Buffering do pitch:** referência do rack compartilhado, incluindo automação. A 48 kHz: Up/Drop 27,0 ms; com afinação, 48,3 ms em Qualidade ou 27,0 ms em Rápida. Os três usam a mesma análise/síntese, sem acumular três atrasos. Mix parcial pode usar até quatro vozes alinhadas. Durante a transição é mostrado o maior modo ainda em uso. Isso **não é latência física medida**. Após retornar/fade, o caminho dry não mantém esse atraso.
* **Filas agora:** quadros atualmente na entrada, no wet preparado e no buffer de saída convertidos em ms nas respectivas taxas. São ocupações instantâneas, não uma medição completa do percurso. Conversores físicos, buffers do driver, resampling e posição do impulso do IR não estão incluídos nessa soma.

Cadeia: **COMP → AFINAÇÃO DIGITAL → UP → DROP → WAH → FILTER → AMP/EQ → GATE → PHASER/TREM → CHORUS → DELAY → REVERB → CAB → MASTER**. Up e Drop podem operar juntos: seus intervalos se somam no rack compartilhado, preservando os mixes; não há três transposições sequenciais. Para baixar a afinação continuamente, use apenas Afinação Digital e deixe os pitches criativos desligados quando desnecessários. Desative afinação digital e os pitches para o caminho com menor atraso; chorus/delay/reverb têm componentes wet com seus próprios tempos e caminho dry imediato.

O modo WASAPI compartilhado, períodos reais do driver, proteção de saída e controle de relógio da 0.10.1 foram preservados. BandLab real e latência física precisam de teste na configuração do usuário.

## Verificação

Build: executar Build.ps1 -SkipNative com as duas DLLs desta versão. Testes específicos: dotnet run --project tests/GuitarDsp.Tests -c Release -- --pedals-only. Perfil sintético por cenário: acrescentar --perf-only --pedals-only --drop-perf (usa o pack e não mede latência física). Resultados desta revisão em VALIDATION.md e validation/v0.13.1-*.

## Limites e resultados

Os ensaios da 0.12 registraram esvaziamentos; a 0.13 separa o I/O do DSP e acrescenta áudio preparado à proteção. Resultados atuais em [VALIDATION.md](VALIDATION.md). A janela da análise e o buffering informado não medem latência física, e a qualidade perceptual ainda depende de teste com sua guitarra.
