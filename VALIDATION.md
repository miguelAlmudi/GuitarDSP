# Validação da versão 0.1

Data: **12 de dezembro de 2026**. Windows x64, build 22631; .NET SDK 11.0.100 compilando para .NET 10/WPF; runtime 10.0.15. Esta validação não mede latência entre entrada e saída.

## Compilação

* Solução completa compilada em Release, **0 avisos e 0 erros**.
* DLL x64 compilada do NAM Core 0.6.2/Eigen fixados, via CMake/Ninja + GCC 16.2.0 do w64devkit 2.12.0. `NAM_SAMPLE_FLOAT`, `NAM_ENABLE_A2_FAST`, `EIGEN_MPL2_ONLY`; runtimes C++ estáticos. Alvo x64/SSE2, sem exigência de AVX.
* SHA-256 da DLL entregue: `9e1308328ceca2fa12da2a76a469f1621b6bf67ce339421cba17a3b287e691ba`.
* NAudio.Core/WASAPI 3.3.0 restaurados do NuGet. Usadas as APIs reais `MMDevice.CreateAudioClient`, `GetSharedModeEnginePeriod`, `InitializeSharedAudioStream`, `AudioCaptureClient` e `AudioRenderClient`.
* Caminho MSVC fornecido em CMake e `.vcxproj`, mas não validado por compilação: o Visual Studio local não continha os headers/bibliotecas C++/Windows SDK necessários. Nenhum instalador foi executado na máquina.

## DSP, arquivos e persistência

**13 testes aprovados, 0 falhas** na execução com enumeração e smoke de áudio. `validation/engine-tests.txt` contém o log; `validation/build.txt` registra o fluxo de build, 11 testes sem hardware e publicação. O teste de hardware é opcional; a execução padrão testa DSP/persistência sem abrir streams físicos.

1. Seleção de período com mínimo/máximo/fundamental; arredondamento e limites.
2. Conversão PCM16/24/32 e float32; valores negativos em PCM24 e saneamento de NaN.
3. Fila limitada: ordem, descarte do mais antigo e falta de frames.
4. IR estéreo curto comparado amostra a amostra com convolução de referência, incluindo blocos parciais.
5. IR de 2048 taps/FFT comparado com convolução direta; 9001 amostras, blocos de 113, tolerância absoluta 1e−5.
6. IR de 44,1 kHz adaptado para 48 kHz: saída finita, não nula e reprodutível. Qualidade auditiva dessa adaptação não avaliada.
7. Modelos upstream `lstm.nam`, `wavenet_a1_standard.nam`, `A2.nam`: carga, processamento finito, saída não nula e repetível.
8. Modelo inválido e taxa de treino incompatível: erro gerenciado, sem propagar exceção C++ pela ABI.
9. Bypass AMP/CAB independente e limite de saída ±0,98 verificados numericamente.
10. Importação NAM/IR, SHA-256/deduplicação, caminhos Unicode, persistência de preset e proteção contra referências fora da biblioteca; JSON inválido preservado.
11. WAV malformado e IR acima de um segundo recusados.
12. Enumeração dos endpoints WASAPI reais.
13. Duplex compartilhado, coexistência com outro capturador/reprodutor e três ciclos de reinício, com saída muda.

## Interface

Janela WPF instanciada, layout renderizado para PNG e fechamento concluído com código 0, incluindo o executável publicado. Biblioteca inicial e seletores populados. Falhas encontradas na inicialização/fechamento do teste visual foram corrigidas. `GuitarDSP-interface.png` é uma captura do WPF, não um mockup.

Não foram automatizados todos os cliques e diálogos de arquivo. Os serviços de importação/presets foram exercitados pelos testes acima. Falta avaliação interativa em outras resoluções/escalas e sessões prolongadas.

## Dispositivos e coexistência

Encontrados 3 endpoints de captura e 5 de reprodução. Teste: `Microfone (3- USB Audio Device)` → `Alto-falantes (3- USB Audio Device)`, ambos 48 kHz. NAM LSTM + IR próprio ativos, `Muted = true`: **toda saída enviada ao dispositivo foi zero**. Nenhum áudio foi salvo; o segundo capturador só contou bytes recebidos.

| Solicitação | Período aceito IN / OUT | Capacidade IN / OUT | Resultado |
|---|---:|---:|---|
| Mínimo do driver | 480 / 480 frames | 1056 / 1056 frames | IAudioClient3 compartilhado |
| 128 frames | 480 / 480 frames | 1056 / 1056 frames | Limitado pelo driver |
| Padrão do driver | 480 / 480 frames | 1056 / 1056 frames | IAudioClient3 compartilhado |

Em cada ciclo, outro `WasapiRecorder` capturou a mesma entrada enquanto outro `WasapiPlayer` reproduziu silêncio na mesma saída por 1,5 segundo. Bytes observados pelo segundo capturador: 291840, 288000 e 289920. Sem fallback de inicialização. **480 frames a 48 kHz = 10 ms de periodicidade**, não latência total.

Contadores: 1536/2016/1536 frames sem entrada disponível, zero descartes e 3/1/1 descontinuidades. Incluem abertura dos streams; os ensaios curtos não estabelecem se houve falhas depois da estabilização. Não se conclui ausência de estalos ou estabilidade prolongada. O fallback padrão existe no código, mas não foi forçado/testado em driver sem IAudioClient3.

## O que falta validar no uso final

* Ouvir guitarra real com NAM/IR; conferir timbre, ruído, nível e resposta ao tocar.
* Gravar de fato no BandLab com monitor wet e backing. Clientes NAudio secundários testam coexistência no Windows, não o comportamento específico do navegador/BandLab.
* Medir round-trip por loopback físico. Não há medição ou promessa de latência igual à do AmpliTube.
* Sessão longa, drift entre interfaces diferentes, CPU elevada, desconexões e suspensão do Windows. Erros detectados encerram o monitor; não há recuperação automática.
* Outros NAMs, formatos extensíveis, drivers/formatos e todos os cliques de UI. Compatibilidade limitada ao motor fixado e ao que este MVP realmente aceita.

## Referências verificadas

* [NAudio WASAPI 3.3.0 no NuGet](https://www.nuget.org/packages/NAudio.Wasapi/3.3.0) e [fontes da versão](https://github.com/naudio/NAudio/tree/v3.3.0).
* [NAM Core 0.6.2](https://github.com/sdatkinson/NeuralAmpModelerCore/tree/v0.6.2): `get_dsp.h`, `dsp.h`, `linear.h`, `wav.cpp` inspecionados; ponte compilada contra esses headers.
* [Contrato Microsoft de InitializeSharedAudioStream](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nf-audioclient-iaudioclient3-initializesharedaudiostream): períodos válidos, compartilhamento e buffer determinado pelo motor.
