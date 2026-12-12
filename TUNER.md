# Afinador — GuitarDSP 0.4

## Como usar

1. Selecione a entrada física da guitarra e o canal correto, como no monitor normal.
2. Clique **AFINADOR** no topo. Deixe **Afinar em silêncio** marcado se quiser silenciar o wet enquanto afina.
3. Escolha a afinação e clique **INICIAR MONITOR** se ele ainda estiver parado. O afinador usa a mesma captura; não abre um driver virtual nem um segundo capturador.
4. Toque **uma corda solta por vez**, abafando as outras. Espere a leitura estabilizar e ajuste as tarraxas.
5. Quando o indicador estiver perto de zero, confira a nota/oitava e a corda indicadas. A faixa verde é de ±3 cents da estimativa do afinador.
6. Clique no botão **AFINADOR · MUDO / AFINADOR ATIVO** para fechar. O monitor volta ao estado de Mudo que você havia escolhido antes.

É um afinador para ajustar as cordas fisicamente; escolher Drop C no menu não transpõe o áudio. Para mudar bastante a afinação, escolha a corda manualmente: partindo de E padrão para Drop C, selecione **6ª corda · C2** antes de baixar a sexta corda. No modo Auto, ele procura o alvo mais próximo, que pode ser outra corda quando você está longe da afinação desejada.

**Cents negativos:** frequência abaixo do alvo, aperte a corda. **Cents positivos:** acima do alvo, afrouxe. O mostrador exibe todo o desvio, mas a agulha é limitada visualmente a −50/+50 cents. Uma oitava errada continua sendo ±1200 cents em seleção manual, nunca zero.

## Afinações incluídas

Todas são listadas da corda mais grossa/grave para a mais fina/aguda. A numeração da UI acompanha a quantidade de cordas. As letras são C=Dó, D=Ré, E=Mi, F=Fá, G=Sol, A=Lá, B=Si; # é sustenido e b é bemol. O número junto à nota no visor é a oitava, não o número da corda.

| Opção | Notas com oitavas, da grave à aguda |
|---|---|
| Padrão / E standard | E2 A2 D3 G3 B3 E4 |
| Drop D | D2 A2 D3 G3 B3 E4 |
| Drop C# | C#2 G#2 C#3 F#3 A#3 D#4 |
| Drop C | C2 G2 C3 F3 A3 D4 |
| Drop B | B1 F#2 B2 E3 G#3 C#4 |
| Drop A — seis cordas | A1 E2 A2 D3 F#3 B3 |
| Meio tom abaixo / Eb standard | Eb2 Ab2 Db3 Gb3 Bb3 Eb4 |
| Um tom abaixo / D standard | D2 G2 C3 F3 A3 D4 |
| C standard | C2 F2 Bb2 Eb3 G3 C4 |
| Double Drop D | D2 A2 D3 G3 B3 D4 |
| DADGAD | D2 A2 D3 G3 A3 D4 |
| Open G | D2 G2 D3 G3 B3 D4 |
| Open D | D2 A2 D3 F#3 A3 D4 |
| Sete cordas — B standard | B1 E2 A2 D3 G3 B3 E4 |
| Sete cordas — Drop A | A1 E2 A2 D3 G3 B3 E4 |
| Cromático | Nota temperada mais próxima dentro da faixa detectada |

Referências de afinações: [Fender: Drop D e Open G](https://www.fender.com/articles/setup/tune-like-a-rock-star), [Fender: afinações alternativas e Drop C](https://www.fender.com/articles/setup/alternate-guitar-tuning), [quadro de afinações Guided Guitar](https://guidedguitar.com/tuner). Os alvos são gerados por temperamento igual de 12 notas e referência A4 escolhida, não por arquivos de áudio baixados.

Padrão e Drop D são pontos de partida simples; Drop C/Drop B dão alvos mais graves. Open G/Open D e DADGAD oferecem outras relações entre cordas para explorar acordes abertos. A afinação física e a estabilidade dependem do instrumento/encordoamento; o app apenas mede o sinal recebido.

## Silêncio, referência e dados salvos

**Afinar em silêncio** zera somente a saída do GuitarDSP enquanto o painel está ativo. Não altera Master, presets, o Mudo normal, o volume do Windows, o direct monitor da interface, a entrada dry gravada pelo BandLab ou a backing track de outro aplicativo. Se você já estava com Mudo marcado, fechar o afinador mantém esse Mudo.

A referência **A4** vai de 430 a 450 Hz, com 440 Hz como padrão. Use outra referência para acompanhar uma fonte que esteja afinada nela. A escolha da afinação, referência e preferência de silêncio são salvas separadamente dos timbres em `state.json`. O afinador começa fechado a cada abertura; não deixa um mute temporário gravado no preset. Presets e configurações anteriores continuam compatíveis.

## Detecção e limites

O afinador lê o **canal dry antes de Gain/AMP/CAB/efeitos**. Uma cópia pequena, filtrada/decimada, passa para um trabalhador de análise separado. A thread de captura não espera o cálculo de pitch. Ao desligar e ligar de novo, uma janela nova é exigida para evitar mostrar uma nota antiga. Sem sinal estável, a nota é apagada; leituras antigas não ficam verdes indefinidamente.

A implementação própria usa o método de diferença periódica YIN com normalização e interpolação, baseado no método descrito por [de Cheveigné e Kawahara (2002)](https://pubmed.ncbi.nlm.nih.gov/12002874/). Não foi copiado código de outro afinador nem adicionada biblioteca externa de pitch.

Faixa pretendida: **45–1000 Hz**, adequada às cordas soltas oferecidas. É **monofônico**: acordes, ruído, harmônicos dominantes, sinal muito fraco, vibrato e ataque da palhetada podem confundir a leitura ou a oitava. Evite tirar conclusões com a corda ainda oscilando muito. O visor precisa de uma janela de áudio para estabilizar; isso é separado da latência do monitor wet, que não foi medida novamente.

Testes sintéticos cobriram notas abertas, desvios em cents, harmônicos/decay/DC, silêncio e ruído. O pior erro nos casos de senoides testados foi **1,477 cents**; isso **não é especificação de precisão com guitarra/interface real**, nem certificação de calibração acústica. A prévia PNG do afinador usa um C2 sintético explicitamente identificado. Consulte `VALIDATION.md` para os ensaios e limitações.
