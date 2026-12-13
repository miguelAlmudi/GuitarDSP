# Componentes e licenças

Na versão 0.10, o wah por tecla é uma implementação própria MIT de filtro TPT e varredura logarítmica. Cry Baby/Dunlop foram consultados como referência de função/gesto. Não há código, áudio, circuito copiado, marca gráfica, firmware, vínculo ou endosso do fabricante, nem alegação de reprodução exata. Não foram adicionadas dependências.

## Novos pedais da versão 0.7

Pitch/phase vocoder, banco Filter Lab, compressor, phaser e tremolo são implementações próprias MIT de técnicas DSP usuais. O phase vocoder usa a FFT do NAudio 3.3.0, já licenciado abaixo; não incorpora código de implementação externa de pitch. Não houve nova dependência. Line 6 FM4 e UltraRig foram consultados como referências de funcionalidades, sem incorporar código, firmware, presets, algoritmos proprietários, imagens ou logotipos. As marcas pertencem aos respectivos titulares; não há vínculo nem endosso, emulação oficial ou controle do hardware. O painel roxo é desenhado em XAML.


Na 0.6, TonePack Vol.1 amplia os dados externos para 20 NAMs do repositório `pelennor2170/NAM_models` (mesma revisão `944ca6718581c60cc5365586d2f378d740e181f3`, GPL-3.0), 11 IRs Jester (CC0, mesmo espelho/revisão já documentado) e seis IRs BestPlugins de **David Fau Casquel**, sob **GPL-2.0-or-later**, preservados do diretório `trunk/IR/BestPlugins_Amps` de [Guitarix](https://github.com/brummer10/guitarix/tree/c18479644306d148985196336f1c291bcfaac632/trunk/IR/BestPlugins_Amps). O aviso específico acompanha os arquivos em `assets/factory/licenses/BestPlugins-origin.txt`; `BestPlugins-GPL-2.0.txt` preserva o COPYING upstream, incluindo textos integrais GPL 2 e 3. São dados externos carregados em runtime, com licença separada do app. Nenhum código Guitarix foi incorporado.

Cinco NAMs experimentais (LSTM4 com pesos matemáticos próprios, sem treinamento) e sete IRs sintéticos foram criados pelo gerador MIT `tools/Create-TonePack.py`; receita, licença e metadados acompanham o pack. Não foram derivados de gravações de amps/caixas comerciais. Não são modelos Meteoro, Orange ou de qualquer outro fabricante. A estrutura do arquivo NAM segue a API/formato aberto do NAM Core MIT; nenhum peso dos exemplos upstream foi copiado.

Os NAMs Orange Rockerverb e ENGL Savage de Tom C declaram origem **Axe-Fx II**; não são anunciados como capturas de hardware Orange/ENGL. O arquivo Mesa `LT_MESA_MARKIV_1` de Roman A mantém origem LT não detalhada, sem inferir equipamento físico. Os seis `MATCHIR` são respostas de correspondência espectral, sem atribuir uma caixa física não informada. Origem e notas por arquivo estão no manifesto.

Meteoro no TONE3000 e os samplers profissionais externos do guia **não estão incluídos nos arquivos redistribuídos**. Seus termos próprios devem ser observados no download pessoal. Não houve download com conta, compra, republicação ou tentativa de remover restrições desses pacotes.


Na 0.5.1, a ponte usa a API `Activation::enable_lut` já presente no NAM Core 0.6.2 MIT para Tanh e configura FTZ/DAZ por thread. Não foram alterados fontes do NAM ou Eigen, arquivos `.nam` ou IRs. A nova DLL tem ABI 2; as demais dependências e licenças permanecem as mesmas.

Na versão 0.5, o conversor de taxa FIR sinc/Blackman, sincronização de relógios, noise gate e seu botão WPF são implementações próprias MIT. Não há nova dependência nem código de efeitos Tank-G. As licenças dos modelos e IRs externos continuam separadas, conforme abaixo.

O código próprio e o IR sintético de demonstração são MIT (LICENSE). Não foram usadas imagens, capturas de amplificadores ou marcas da Tank-G/AmpliTube. A inspiração é apenas a disposição simples de controles. Não há suporte a arquivos proprietários Tank-G.

* NAudio.Core e NAudio.Wasapi **3.3.0**, MIT, Mark Heath e contribuidores. [Código da versão](https://github.com/naudio/NAudio/tree/v3.3.0), commit `4f8889e2bd34c3978a25652c6c172fa1502ccba3`. Texto em `licenses/NAudio-MIT.txt`. Pacotes restaurados via NuGet; manifests `packages.lock.json` fixam versões e hashes.
* NeuralAmpModelerCore **0.6.2**, MIT, Steven Atkinson. [Código da versão](https://github.com/sdatkinson/NeuralAmpModelerCore/tree/v0.6.2), commit `c52bc01c510fefeb466b674a6f4441719f690177`. Fonte original incluído em `vendor/NeuralAmpModelerCore`, licença em `licenses/NAM-MIT.txt`. Exemplos upstream são fixtures de teste; não são anunciados como timbres de produção.
* Eigen, commit **bc3b39870ecb690a623a3f49149a358b95c5781d**, fornecido pelo submódulo NAM. [Fonte](https://gitlab.com/libeigen/eigen/-/tree/bc3b39870ecb690a623a3f49149a358b95c5781d). Principalmente MPL-2.0; avisos adicionais em `licenses/Eigen-*`. Compilação usa `EIGEN_MPL2_ONLY`. Headers utilizados, sem alterações, disponíveis em `vendor/NeuralAmpModelerCore/Dependencies/eigen`. Preserve esses avisos e disponibilize o fonte coberto ao redistribuir a DLL.
* nlohmann/json, MIT, Niels Lohmann. Header original fornecido pelo NAM em `Dependencies/nlohmann/json.hpp` com seu aviso de copyright; cópia em `licenses/nlohmann-json-MIT.txt`.
* A distribuição pré-compilada usa GCC **16.2.0**, MinGW-w64, via [w64devkit 2.12.0](https://github.com/skeeto/w64devkit/releases/tag/v2.12.0). GCC runtime/libstdc++: GPLv3 com GCC Runtime Library Exception 3.1, textos `licenses/GCC-*`; runtime MinGW-w64 em `licenses/MinGW-w64-runtime.txt`. As exceções permitem a distribuição do aplicativo sob MIT nas condições descritas nesses textos. Fontes e receitas do toolchain estão na release upstream. O toolchain não é parte do aplicativo.
* .NET/WPF: runtime Microsoft sob suas licenças de distribuição. A versão portátil dependente de framework requer .NET Desktop Runtime 10 x64; não inclui o runtime.
* System.Numerics.Tensors **9.0.0**, dependência transitiva do NAudio.Core, MIT, .NET Foundation e contribuidores. Licença e avisos fornecidos pelo pacote em `licenses/System.Numerics.Tensors-*`. Versão e hash fixados nos lockfiles.

Modelos NAM e IRs importados mantêm as licenças de seus autores. Este projeto não concede direitos sobre arquivos importados e não baixa modelos comerciais ou de terceiros automaticamente. AudioDSPTools aparece no snapshot upstream, mas não é compilado nem utilizado pela DLL.

## Pacote de timbres da versão 0.2

* Quatro modelos de `pelennor2170/NAM_models`, revisão `944ca6718581c60cc5365586d2f378d740e181f3`, sob **GPL-3.0**: Tim R (Fender Twin e JCM2000), Phillipe P (Vox AC15) e Helga B (5150). São arquivos de dados `.nam` externos, carregados em runtime, com seus próprios termos. Os bytes originais são preservados; nomes locais foram simplificados. Fonte preferida `.nam`, nomes originais, URLs e hashes estão em `assets/factory/manifest.json`; texto integral GPL e declaração upstream em `assets/factory/licenses/`. Essa licença dos modelos é separada da licença MIT do código próprio.
* Quatro IRs de **Bastian Karschewski / Jester Dyne Productions**, **CC0-1.0**, pacotes Brutal/Emerald. Obtidos do espelho BellyDSP, revisão `6100f85509d9cb4f4e352b0f6551c9857bd09c85`, com corte/fade para até 1 s documentados por esse espelho. Não houve processamento adicional de áudio no GuitarDSP. Manifesto e `Jester-origin.txt` registram os créditos e links; licença CC0 integral acompanha os WAVs. Nenhum código do BellyDSP foi utilizado.
* Chorus, delay e reverb desta versão são implementações próprias de algoritmos DSP comuns; não incluem plugins VST nem copiam efeitos proprietários. Marcas nos nomes dos modelos apenas identificam a captura descrita pelo contribuidor; não implicam vínculo ou endosso.

Na versão 0.3, o EQ do app (equações usuais de biquads, implementação própria), Bright/Sag do Drive básico e o controle WPF de potenciômetro também são código próprio sob MIT. Nenhum desenho, textura, circuito ou componente de controle de um amplificador comercial foi copiado. Os modelos NAM e IRs continuam com suas licenças separadas acima.

Na versão 0.4, o afinador, catálogo de notas e o medidor WPF também são código próprio sob MIT. A detecção usa uma implementação própria do método YIN, descrito por Alain de Cheveigné e Hideki Kawahara, JASA 111(4), 2002, DOI 10.1121/1.1458024. Não foi incorporado código de implementações externas nem áudio de referência de terceiros.
