# Biblioteca visual — 0.17

Clique no seletor de **AMP**, **Caixa / IR** ou **Presets** para abrir uma janela maior. Os três têm categorias, busca, lista com rolagem, ícones e detalhes. Em janelas estreitas, as categorias passam para um menu no topo. Nenhum modelo é carregado para desenhar a biblioteca.

- **Tipos:** Todos, Limpo, Overdrive/Crunch, Distorção, Fuzz, Multi/versátil e Sem tipo. Nos presets, continuam valendo também os checkboxes do painel principal: um preset oculto por eles não aparece no seletor nem nas setas.
- **IRs:** as categorias são sugestões de combinação. Um IR versátil pode aparecer tanto em Limpo quanto em Distorção e em Multi. Isso não transforma o IR num gerador de distorção. Match IR e experimentos ficam identificados.
- **Busca:** aceita partes do nome, marca, autor e descrição, sem depender de maiúsculas ou acentos. Nos presets, também encontra o AMP e o IR associados. Várias palavras restringem a busca juntas.
- Clique numa linha para ver detalhes. **Usar seleção**, Enter ou duplo clique confirmam; **Cancelar/Escape** fecham sem aplicar a escolha. Seta para baixo no campo de busca entra na lista. A seleção atual fica indicada ao abrir.
- Para mudar AMP/IR individualmente, pare o monitor, como nas versões anteriores. Presets podem ser carregados com o monitor ligado: controles compatíveis são atualizados juntos; trocar AMP/IR/perfil exige a pausa de preparação já existente. As setas do painel continuam funcionando na ordem filtrada.
- Os atalhos de Pitch/Drop/Wah são liberados ao mudar o foco para a janela de seleção, como ao trocar para outra janela. Isso evita gestos presos; o timbre/preset só é substituído após confirmar.

Os ícones vetoriais são desenhos próprios do GuitarDSP: combo limpo, cabeçote de alto ganho, caixas 1x/2x/4x, resposta espectral e pedais de preset. Verde identifica clean; âmbar, crunch; vermelho, distorção; roxo, fuzz; azul, multi; cinza, sem tipo. Tamanho de caixa só usa uma indicação explícita do nome; sem ela, o desenho é genérico. Não são fotografias, logotipos ou prova do equipamento usado na captura. Os desenhos são estáticos e armazenados em cache, sem animação ou downloads durante o uso.

## Novos timbres

Dez NAMs comunitários adicionais, todos indicados como distorção:

| Modelo | Ajuste declarado na origem |
|---|---|
| Peavey 6505+ — Helga B | Canal red + MXR Drive V2 |
| Peavey XXX — Helga B | KT77 + OD808 |
| Marshall JVM — Phillipe P | OD1 green + M77 |
| Marshall JCM2000 — Tim R | Lead 2 / Gain 8 |
| Laney GH100S — Phillipe P | Hi / HiNoon |
| Bugera 6262 — Phillipe P | Lead + M77 |
| Splawn Pro Mod — Tim R | Gear 2 / OD2 / Gain 10 |
| Ceriatone King Kong — George B | Canal 2 / modo 80s |
| Driftwood Nightmare — Tudor N | High Gain + HM2 |
| Peavey 5150 BlockLetter — Helga B | Boosted |

São dados do acervo [NAM_models](https://github.com/pelennor2170/NAM_models/tree/944ca6718581c60cc5365586d2f378d740e181f3), sob GPL-3.0 declarada no README upstream. Origem, autor, endereço fixado e hash de cada arquivo ficam no manifesto. Não são capturas oficiais, nem foram comparados aqui com os amps físicos. Os nomes informam ajustes da fonte; não se promete presença/ausência de caixa quando não documentada, taxa de treino desconhecida ou qualidade profissional.

Seis novos **Match IRs** do BestPlugins Mega Pack 2, de **David Fau Casquel**, preservados do [Guitarix](https://github.com/brummer10/guitarix/tree/c18479644306d148985196336f1c291bcfaac632/trunk/IR/BestPlugins_Amps), sob GPL-2.0-or-later: Fortin Natas, Randall Satan, Krank Krankenstein, DV Mark Triple 6, Splawn Nitro e Randall Thrasher. São respostas de correspondência espectral; não documentam uma caixa física ou microfone específico. Os nomes não significam um novo modelo NAM desses amps. A licença e os créditos acompanham os arquivos; não foi incorporado código Guitarix.

Dez presets **HG 01–10** combinam os NAMs novos com os Match IRs. Começam com Gain 0 dB e Volume −3 dB; o Master foi ajustado individualmente entre −34,5 e −18,5 dB para aproximar os níveis de uma frase sintética de teste. Isso não garante volume percebido igual com toda guitarra; ajuste antes de tocar. São pontos de partida próprios, sem gate ou outros efeitos ativados automaticamente. Os 51 presets anteriores, inclusive os de bandas, permanecem intactos.

Total de fábrica: **45 NAMs, 40 IRs e 61 presets**, além do Drive básico e do IR de demonstração. Conteúdo novo é instalado uma vez, com coleção separada: nomes pessoais coincidentes e exclusões são preservados. Não foram modificados modelos anteriores nem suas referências.

## Desempenho e verificação

O áudio continua no motor da 0.16: mesmas DLLs NAM/Pitch, filas, proteção, WASAPI compartilhado, conversão de taxa e opção Ao vivo. O seletor usa uma lista virtualizada, desenhos vetoriais congelados em cache e metadados preparados ao recarregar a biblioteca. Busca/categorias não fazem inferência NAM, convolução, leitura dos pesos ou mudança de parâmetros. Só o AMP/IR ativo é processado, com os históricos de bypass já existentes.

Modelos diferentes podem exigir mais CPU e soar em níveis diferentes; a biblioteca maior não garante custo idêntico entre amps. Resultados medidos, ensaio compartilhado e limites em [VALIDATION.md](VALIDATION.md). Latência física não foi medida.

Para reproduzir os downloads novos: `python tools/Expand-HighGainLibrary.py` (Python 3, biblioteca padrão). Configuração com revisões e objetos Git fixados em `tools/high-gain-library-v0.17.json`. O script verifica os bytes, não substitui um asset existente por conteúdo diferente e não regrava as coleções de presets antigas. Regressão: `dotnet run --project tests/GuitarDsp.Tests -c Release`; testes específicos: acrescente `-- --browser-only`. Perfil offline dos amps: `-- --pack-profile`.
