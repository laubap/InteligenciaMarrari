# Contrato das telas da demo (IAApi ↔ IAFront)

Data: 01/12/2026 · Demo: 07/12/2026 · Situação: **aprovado em 01/12; implementado**

Rotas para o IAFront construir com dados de exemplo enquanto a IAApi implementa:

| # | Tela | Rota | Grava? |
|---|---|---|---|
| A | Importação técnica | `POST /api/importacao-tecnica/{clienteId}/simular` e `/aplicar` | só o `aplicar` |
| B | Configuração da IA | `GET /api/configuracao-ia/{clienteId}/painel` | não |
| C | Detalhe técnico | `GET /api/anomalias/{id}/detalhe-tecnico` | não |
| D | Desativar, reativar e apagar tag | `POST /api/tags/configurar` e `DELETE /api/tags/{clienteId}/{tagName}` (as duas já existiam) | sim |
| E | Treino do perfil: estados do regime (07/12, branch `feat/treino-por-estado`, **não mesclado**) | `POST /api/tags/treinar-perfil` com `inicio` e `fim` (já existia; só um campo novo na resposta) | não (simulação) |
| F | Apagar relação entre tags (07/12, branch `feat/apagar-relacao`, **não mesclado**) | `DELETE /api/relacoes-tags/{clienteId}/{id}?carimboAtual=…` | sim |

A, B e C são novas. Das existentes, muda só o que está em D. Os números dos exemplos são **ilustrativos**: não são medições nem validam cenário do CP300. Os limites de regra são os do `config/regras/regras_PK2.json`.

## Convenções

- JSON em camelCase, UTF-8. Campo sem valor vem `null`; lista sem itens vem `[]`. O front ignora campo que não conhece.
- Data e hora: local da IAApi, sem fuso (`"2026-12-07T10:32:00"`), como a `dataDeteccao` de hoje.
- **Nota sempre de 0 a 100.** O `score` de `GET /api/anomalias` continua na escala antiga (0 a 5).
- Erro: `{ "erro": "frase para a tela", "motivo": "codigo_estavel" }`. O front decide pelo `motivo`.
- `clienteId` vale sem diferenciar maiúsculas; nada de outro cliente é devolvido.
- **Medida** (todo valor de processo nas telas A e C):

```json
{ "valor": 105.0, "unidade": "m3/h", "texto": "105 m3/h", "leitura": 1050 }
```

| Campo | Significado |
|---|---|
| `valor` | escala de engenharia (unidade `x10` já dividida por 10) |
| `unidade` | unidade sem a escala; `""` quando a tag não tem unidade |
| `texto` | pronto para mostrar, em pt-BR, até 3 casas |
| `leitura` | como veio do Bridge, só para a dica do mouse |

A regra é a mesma do `utils/unidade.ts` do IAFront (`x10`, `x 100`, `×10`, `*10`, `x0,1` no fim). A unidade vem do catálogo do Bridge. Com o Bridge fora, `valor` = `leitura`, `unidade` = `""` e a resposta traz `unidadesDisponiveis: false`.

---

## A. Importação técnica

### A.1 Arquivo

O formato do `regras_PK2.json` (comentários `//` e vírgula final aceitos; campo desconhecido é erro) com **três seções novas**, `tiposTag`, `equipamentosTag` e `regimes`:

```json
{
  "cliente": "PK2",
  "tiposTag": [
    { "tag": "TAG40", "tipo": "contador" },
    { "tag": "TAG42", "tipo": "digital" },
    { "tag": "TAG46", "tipo": "setpoint" }
  ],
  "equipamentosTag": [
    { "tag": "TAG27", "equipamento": "Bomba B-01" },
    { "tag": "TAG28", "equipamento": "Bomba B-02" }
  ],
  "regimes": [
    {
      "tag": "TAG28",
      "componentes": [
        { "tag": "TAG43", "mapa": "2:2;*:0" },
        { "tag": "TAG42", "mapa": "2:2;*:0" },
        { "tag": "TAG46", "mapa": "380:380;*:450" }
      ]
    },
    { "tag": "TAG26", "componentes": [ { "tag": "TAG45" } ] }
  ],
  "contadorVida": [
    { "tag": "TAG40", "avancoEsperadoPorMinuto": 60, "valorMaximo": 59999 }
  ],
  "estadoEquipamento": [
    { "tag": "TAG42", "equipamento": "Bomba B-01", "estadosAnomalos": "4=Falha",
      "rotulosEstados": "0=Parada;1=Partindo;2=Operando;3=Parando;4=Falha;5=Manutenção" }
  ],
  "faixaValida": [
    { "tag": "TAG22", "minimo": 0, "maximo": 1000, "minimoIndicaFalha": true, "maximoIndicaFalha": true,
      "observacao": "valor de fábrica, a confirmar no CLP" }
  ],
  "valorCongelado": [],
  "somenteEvidenciaIndependente": [ { "tag": "TAG34" } ],
  "balancoMassa": [
    { "tag": "TAG22", "fluxos": "TAG26=+1;TAG25=-1", "coeficiente": 0.03333, "toleranciaDeficit": 2.95,
      "saltoMaximoPorMinuto": 30.7 }
  ]
}
```

| Seção nova | Campos | Grava em |
|---|---|---|
| `tiposTag` | `tag`, `tipo`: `analogico`, `digital`, `contador` ou `setpoint`. Os da tela de contexto (`temperatura`, `pressao`, `vazao`, `nivel`, `vibracao`) também são aceitos, mas não mudam a detecção | `TagContextoIa.TipoRepresentacao` (o resto do contexto não muda). Reimportar só remove tipo que muda a detecção; `temperatura` e afins são da tela de contexto |
| `equipamentosTag` (opcional) | `tag`, `equipamento` (texto, até 100 caracteres) | `TagContextoIa.Equipamento`. Só para as telas (é o `tag.equipamento` do detalhe); não cria equipamento e a detecção não lê. Reimportar com a seção presente substitui **todos** os equipamentos de tag do cliente, inclusive os escritos na tela de contexto |
| `regimes` | `tag`; `componentes` (1 ou mais, na ordem): `tag`, `mapa` (opcional), `toleranciaEstado` (0,001). Opcionais: `lagMinutos` (0), `toleranciaAlinhamentoMinutos` (2), `minimoAmostras` (30), `ativo` (true) | `TagsRegimesOperacionaisIa` + `TagsRegimesComponentesIa` |

- `ativo` e `observacao` valem como hoje nas seções de regra. Nas três novas, só `regimes` tem `ativo`.
- Os valores do arquivo ficam na escala da **leitura** (como hoje). Só a tela converte.
- Regime de **um** componente não usa mapa (a detecção não lê): `mapa` nesse caso gera aviso e não é gravado.
- `relacoesTags` é aceita e ignorada (aviso); o conteúdo dela não é validado.

### A.2 Simular

`POST /api/importacao-tecnica/{clienteId}/simular`

- Corpo: **o texto do arquivo, sem modificar** (o front não deve passar por `JSON.parse`, por causa dos comentários). `Content-Type: application/json`. Até 1 MB.
- Não grava nada.

Resposta **200** (arquivo válido; pode ter avisos):

```json
{
  "clienteId": "PK2",
  "podeAplicar": true,
  "hash": "9f2c4b7e0d6a1358c2f94e7ab1605d3378e1c9a45bd20f6ce3914a7d58b06e12",
  "unidadesDisponiveis": true,
  "resumo": { "tags": 4, "entra": 4, "muda": 1, "sai": 1, "igual": 1, "ignorado": 1 },
  "erros": [],
  "avisos": [
    { "codigo": "relacoes_ignoradas", "secao": "relacoesTags", "tag": null,
      "mensagem": "O arquivo tem 7 relações entre tags. Elas não são importadas: crie as relações na tela Relações entre tags." },
    { "codigo": "tag_nao_cadastrada", "secao": "faixaValida", "tag": "TAG33",
      "mensagem": "TAG33 não está cadastrada. A regra dela fica de fora; cadastre a tag e importe de novo." },
    { "codigo": "equipamento_sera_criado", "secao": "estadoEquipamento", "tag": "PK2.TAG42",
      "mensagem": "O equipamento Bomba B-01 ainda não existe e será criado." },
    { "codigo": "detector_desligado", "secao": "balancoMassa", "tag": null,
      "mensagem": "O detector de balanço de massa está desligado para o PK2. A regra é gravada, mas só vale depois de ligar." }
  ],
  "equipamentos": [ { "nome": "Bomba B-01", "situacao": "entra" } ],
  "tags": [
    {
      "tagName": "PK2.TAG22",
      "tagArquivo": "TAG22",
      "descricao": "Nível do reservatório",
      "situacao": "muda",
      "itens": [
        {
          "secao": "faixaValida",
          "titulo": "Faixa válida",
          "situacao": "muda",
          "frase": "Faixa válida passa de 0 a 90 % para 0 a 100 %.",
          "campos": [
            { "campo": "maximo", "titulo": "Máximo", "antes": "90 %", "depois": "100 %",
              "leituraAntes": 900, "leituraDepois": 1000, "mudou": true },
            { "campo": "minimo", "titulo": "Mínimo", "antes": "0 %", "depois": "0 %",
              "leituraAntes": 0, "leituraDepois": 0, "mudou": false }
          ]
        },
        {
          "secao": "balancoMassa",
          "titulo": "Balanço de massa",
          "situacao": "entra",
          "frase": "Nível comparado com a vazão que entra (TAG26) e a que sai (TAG25); avisa se faltar mais de 0,295 % por minuto.",
          "campos": [
            { "campo": "fluxos", "titulo": "Vazões", "antes": null, "depois": "entra TAG26; sai TAG25",
              "leituraAntes": null, "leituraDepois": null, "mudou": true },
            { "campo": "toleranciaDeficit", "titulo": "Tolerância", "antes": null, "depois": "0,295 % por minuto",
              "leituraAntes": null, "leituraDepois": 2.95, "mudou": true }
          ]
        }
      ]
    },
    {
      "tagName": "PK2.TAG28",
      "tagArquivo": "TAG28",
      "descricao": "Corrente M-02",
      "situacao": "entra",
      "itens": [
        {
          "secao": "regimes",
          "titulo": "Regime de operação",
          "situacao": "entra",
          "frase": "O normal passa a ser separado por TAG43 (2 ou outro), TAG42 (2 ou outro) e TAG46 (380 ou outro).",
          "campos": [
            { "campo": "componentes", "titulo": "Tags do regime", "antes": null, "depois": "TAG43; TAG42; TAG46",
              "leituraAntes": null, "leituraDepois": null, "mudou": true }
          ]
        }
      ]
    },
    {
      "tagName": "PK2.TAG42",
      "tagArquivo": "TAG42",
      "descricao": "Estado B-01",
      "situacao": "entra",
      "itens": [
        {
          "secao": "tiposTag",
          "titulo": "Tipo da tag",
          "situacao": "entra",
          "frase": "Tipo passa a ser digital: os detectores estatísticos deixam de avaliar esta tag.",
          "campos": [
            { "campo": "tipo", "titulo": "Tipo", "antes": null, "depois": "digital",
              "leituraAntes": null, "leituraDepois": null, "mudou": true }
          ]
        },
        {
          "secao": "estadoEquipamento",
          "titulo": "Estado do equipamento",
          "situacao": "entra",
          "frase": "Bomba B-01: avisa quando o estado for Falha (4).",
          "campos": [
            { "campo": "equipamento", "titulo": "Equipamento", "antes": null, "depois": "Bomba B-01",
              "leituraAntes": null, "leituraDepois": null, "mudou": true },
            { "campo": "estadosAnomalos", "titulo": "Estados que avisam", "antes": null, "depois": "4 = Falha",
              "leituraAntes": null, "leituraDepois": null, "mudou": true }
          ]
        }
      ]
    },
    {
      "tagName": "PK2.TAG24",
      "tagArquivo": null,
      "descricao": "Pressão de recalque",
      "situacao": "sai",
      "itens": [
        {
          "secao": "valorCongelado",
          "titulo": "Valor congelado",
          "situacao": "sai",
          "frase": "O ajuste de valor congelado (15 min) é removido; volta a valer o padrão de 10 min.",
          "campos": [
            { "campo": "minimoMinutos", "titulo": "Minutos parado", "antes": "15 min", "depois": null,
              "leituraAntes": 15, "leituraDepois": null, "mudou": true }
          ]
        }
      ]
    }
  ]
}
```

| Campo | Regra |
|---|---|
| `resumo` | `tags` conta as tags listadas; as outras contam **itens** (tag + seção). `igual` não vem em `tags[]` |
| `situacao` da tag | igual à dos itens; itens diferentes entre si ⇒ `muda` |
| `situacao` do item | `entra`, `muda`, `sai` (os `igual` só entram na contagem) |
| `secao` | `tiposTag`, `equipamentosTag`, `regimes`, `contadorVida`, `estadoEquipamento`, `faixaValida`, `valorCongelado`, `somenteEvidenciaIndependente`, `balancoMassa` |
| `campos[].antes` / `depois` | texto pronto, em escala de engenharia; `null` = não existia ou deixa de existir |
| `campos[].leituraAntes` / `leituraDepois` | número como gravado; `null` para texto |
| `tagArquivo` | nome escrito no arquivo; `null` quando a tag só existe no banco (`sai`) |

Resposta **422** (arquivo com erro): o mesmo corpo com `podeAplicar: false`, `hash: null`, `tags: []` e **todos** os erros de uma vez:

```json
{
  "clienteId": "PK2",
  "podeAplicar": false,
  "hash": null,
  "unidadesDisponiveis": true,
  "resumo": { "tags": 0, "entra": 0, "muda": 0, "sai": 0, "igual": 0, "ignorado": 0 },
  "erros": [
    { "codigo": "valor_invalido", "secao": "faixaValida", "indice": 0, "tag": "TAG22", "campo": "maximo",
      "mensagem": "O máximo precisa ser maior que o mínimo." },
    { "codigo": "tipo_desconhecido", "secao": "tiposTag", "indice": 2, "tag": "TAG46", "campo": "tipo",
      "mensagem": "Tipo 'analógica2' não existe. Use analogico, digital, contador ou setpoint." }
  ],
  "avisos": [],
  "equipamentos": [],
  "tags": []
}
```

Outros status: **400** `corpo_vazio`, `arquivo_grande`; **500** `banco_sem_migration`.

**Erros** (impedem aplicar):

| `codigo` | Quando |
|---|---|
| `json_invalido` | não é JSON; `mensagem` traz a linha e a coluna. Neste erro e em valor com o tipo errado (texto no lugar de número), só esse erro aparece |
| `cliente_diferente` | o `cliente` do arquivo não é o da tela |
| `campo_desconhecido` | campo ou seção que não existe (erro de digitação) |
| `campo_obrigatorio`, `valor_invalido` | validações de hoje |
| `tipo_desconhecido` | `tipo` fora da lista |
| `tag_repetida` | mesma tag duas vezes na seção |
| `tag_proibida` | tag da lista proibida do cliente, em qualquer papel |
| `regime_invalido` | componente repetido, igual à própria tag, ou mapa com sintaxe errada |
| `equipamento_ambiguo` | dois equipamentos com o mesmo nome |
| `somente_regras_sem_regra` | tag "só regras" ficaria sem nenhuma regra ativa, contando o arquivo, as seções não tocadas e as relações já criadas na tela |
| `nada_a_importar` | nenhuma entrada sobrou |

**Avisos** (não impedem):

| `codigo` | Quando |
|---|---|
| `relacoes_ignoradas` | o arquivo tem `relacoesTags` |
| `tag_nao_cadastrada` | a tag não está em `TagsIaConfig`; só aquela entrada fica de fora. Vazões do balanço e componentes de regime não precisam estar cadastrados |
| `tag_sem_perfil` | a tag ainda não foi treinada |
| `equipamento_sera_criado` | o equipamento citado não existe |
| `detector_desligado` | a regra é gravada, mas o detector está desligado para o cliente |
| `regime_combinado_desligado` | regime com 2 ou mais componentes e a chave desligada |
| `mapa_ignorado` | mapa em regime de um componente |
| `secao_ausente` | a seção não está no arquivo; o que existe no banco fica como está |
| `tipo_muda_deteccao` | o tipo muda quais detectores avaliam a tag |
| `unidade_indisponivel` | Bridge fora; valores na escala da leitura |

### A.3 Aplicar

`POST /api/importacao-tecnica/{clienteId}/aplicar?hash={hash da prévia}`

- Corpo: o **mesmo texto** do `simular`.
- A API refaz a prévia com o arquivo e o banco de agora e compara o hash. Diferente ⇒ **409**, nada gravado. O hash cobre o conteúdo do arquivo e o estado do banco nas linhas envolvidas; não cobre espaços nem comentários. Não vence por tempo.
- Grava tudo numa transação ou nada. Vale a partir da próxima leitura, sem reiniciar.

Resposta **200**:

```json
{
  "clienteId": "PK2",
  "alterado": true,
  "hash": "9f2c4b7e0d6a1358c2f94e7ab1605d3378e1c9a45bd20f6ce3914a7d58b06e12",
  "aplicadoEm": "2026-12-07T09:41:12",
  "resumo": { "tags": 4, "entra": 4, "muda": 1, "sai": 1, "igual": 1, "ignorado": 1 },
  "equipamentosCriados": [ "Bomba B-01" ],
  "avisos": [],
  "arquivoAnterior": {
    "cliente": "PK2",
    "tiposTag": [],
    "equipamentosTag": [],
    "regimes": [],
    "contadorVida": [],
    "estadoEquipamento": [],
    "faixaValida": [ { "tag": "PK2.TAG22", "minimo": 0, "maximo": 900, "minimoIndicaFalha": true, "maximoIndicaFalha": true } ],
    "valorCongelado": [ { "tag": "PK2.TAG24", "minimoMinutos": 15 } ],
    "somenteEvidenciaIndependente": [],
    "balancoMassa": []
  }
}
```

- `alterado: false` quando não havia nada para mudar.
- `arquivoAnterior` é o estado de antes, no formato de importação: a tela pode oferecer "baixar configuração anterior", e importá-lo desfaz a importação. Equipamento criado não é apagado.

| Status | `motivo` | O que a tela faz |
|---|---|---|
| 400 | `hash_ausente`, `corpo_vazio`, `arquivo_grande` | erro de uso |
| 409 | `previa_diferente` | mostra a prévia nova, que vem no campo `previa` (mesmo corpo do `simular`) |
| 422 | — | o mesmo corpo de erro do `simular` |

```json
{ "erro": "A configuração mudou desde a prévia. Confira a prévia nova antes de aplicar.", "motivo": "previa_diferente", "previa": {} }
```

(no exemplo acima, `previa` está vazia só para encurtar)

### A.4 Reimportar substitui

- Seção **presente** no arquivo: substitui a seção inteira do cliente. O que está no banco e não está no arquivo **sai**. Lista vazia (`[]`) tira tudo da seção.
- Seção **ausente**: não mexe; aviso `secao_ausente`.
- Reimportar o mesmo arquivo: tudo `igual`, `alterado: false`.
- Relações entre tags, perfis treinados, descrições e tags cadastradas nunca são tocados.
- Entrada fora por `tag_nao_cadastrada` não remove nada: não há linha dela no banco.

---

## B. Painel "Configuração da IA"

`GET /api/configuracao-ia/{clienteId}/painel`

- Só lê: configuração em memória da API e contagens do banco. Não chama o Bridge. É diferente do `GET /api/configuracao-ia/{clienteId}` de hoje, que cria uma linha e guarda campos (sensibilidade, confiança mínima) que a detecção **não lê**. Só aparece aqui o que a detecção usa.
- **200** sempre, mesmo sem tag cadastrada.

```json
{
  "clienteId": "PK2",
  "geradoEm": "2026-12-07T09:45:00",
  "resumo": {
    "tagsMonitoradas": 24, "tagsComPerfil": 22, "tagsComRegime": 8, "tagsSomenteRegras": 4, "relacoesAtivas": 3,
    "detectoresLigados": 12, "detectoresTotal": 13
  },
  "chaves": [
    { "id": "historicoCausal", "nome": "Histórico causal", "ligada": true,
      "descricao": "A IA compara cada leitura só com o que veio antes dela." },
    { "id": "regimeCombinado", "nome": "Regime combinado", "ligada": true,
      "descricao": "O normal pode depender de mais de um equipamento ao mesmo tempo (por exemplo, B-01 ligada e B-02 parada)." }
  ],
  "detectores": [
    {
      "id": "zScore", "nome": "Z-Score", "grupo": "media", "ligado": true, "motivoDesligado": null,
      "descricao": "Mede quanto a leitura se afasta da média normal da tag.",
      "peso": 0.15, "pesoPercentual": 15, "tagsComRegra": null,
      "parametros": [
        { "id": "zScoreThreshold", "nome": "Limite", "tipo": "limite", "valor": 3.0, "unidade": "desvios", "texto": "3 desvios",
          "descricao": "A partir desta distância da média, o detector aponta anomalia." }
      ]
    },
    {
      "id": "levelShift", "nome": "Mudança de patamar", "grupo": "media", "ligado": true, "motivoDesligado": null,
      "descricao": "Percebe quando o sinal muda de nível e fica no nível novo.",
      "peso": 0.10, "pesoPercentual": 10, "tagsComRegra": null,
      "parametros": [
        { "id": "levelShiftPreviousWindow", "nome": "Janela anterior", "tipo": "janela", "valor": 20, "unidade": "leituras",
          "texto": "20 leituras", "descricao": "Leituras usadas como referência do nível antigo." },
        { "id": "levelShiftRecentWindow", "nome": "Janela recente", "tipo": "janela", "valor": 10, "unidade": "leituras",
          "texto": "10 leituras", "descricao": "Leituras usadas para medir o nível novo." }
      ]
    },
    {
      "id": "isolationForest", "nome": "Isolation Forest", "grupo": "media", "ligado": false, "motivoDesligado": "sem_modelo_treinado",
      "descricao": "Modelo que aprende o conjunto de leituras normais. Só participa nas tags com modelo treinado.",
      "peso": 0.25, "pesoPercentual": 25, "tagsComRegra": 0,
      "parametros": []
    },
    {
      "id": "relacaoTags", "nome": "Relação entre tags", "grupo": "regra", "ligado": true, "motivoDesligado": null,
      "descricao": "Calcula o valor esperado da tag a partir de outras e compara com o medido.",
      "peso": null, "pesoPercentual": null, "tagsComRegra": 1,
      "parametros": [
        { "id": "janelaMinutosPadrao", "nome": "Janela", "tipo": "janela", "valor": 10, "unidade": "min", "texto": "10 min",
          "descricao": "O desvio é a média destes minutos." },
        { "id": "persistenciaMinutosPadrao", "nome": "Confirmações", "tipo": "janela", "valor": 3, "unidade": "avaliações",
          "texto": "3 avaliações", "descricao": "Avaliações seguidas fora da tolerância para confirmar." }
      ]
    }
  ],
  "decisao": [
    { "id": "ensembleThreshold", "nome": "Nota para anomalia", "tipo": "limite", "valor": 60, "unidade": "de 100", "texto": "60 de 100",
      "descricao": "A média ponderada dos detectores do grupo média precisa chegar a esta nota. Detector que não se aplica à tag sai da conta e o peso dele é redistribuído." },
    { "id": "regraConfirma", "nome": "Regra confirma sozinha", "tipo": "chave", "valor": true, "unidade": "", "texto": "Sim",
      "descricao": "Um detector do grupo regra que confirma já é anomalia, com nota 100, mesmo com a média baixa." },
    { "id": "horasHistorico", "nome": "Histórico usado", "tipo": "janela", "valor": 24, "unidade": "h", "texto": "24 h",
      "descricao": "Quanto do passado é buscado a cada leitura." },
    { "id": "intervaloMonitor", "nome": "Intervalo de análise", "tipo": "janela", "valor": 1, "unidade": "min", "texto": "1 min",
      "descricao": "Pausa entre uma rodada de análise e a próxima." }
  ]
}
```

| Campo | Valores |
|---|---|
| `detectores[].id` | média: `zScore`, `mad`, `ewma`, `rateOfChange`, `persistence`, `levelShift`, `isolationForest`; regra: `valorCongelado`, `contadorVida`, `estadoEquipamento`, `faixaValida`, `balancoMassa`, `relacaoTags` |
| `grupo` | `media` (entra na nota com peso) ou `regra` (confirma sozinho) |
| `motivoDesligado` | `null`, `chave_desligada`, `cliente_fora_da_lista`, `sem_modelo_treinado` |
| `parametros[].tipo` | `limite`, `janela`, `chave` |
| `tagsComRegra` | tags do cliente com a regra cadastrada (ou com modelo, no Isolation Forest); `null` quando vale para todas |

Cada item sempre traz `descricao`. A lista completa vem na resposta real; o exemplo mostra um de cada tipo.

---

## C. Detalhe técnico da anomalia ou do episódio

`GET /api/anomalias/{id}/detalhe-tecnico?clienteId={clienteId}&escopo={leitura|episodio}`

| Parâmetro | Regra |
|---|---|
| `id` | id da leitura gravada, o mesmo de `GET /api/anomalias`. No episódio, qualquer leitura dele serve |
| `clienteId` | obrigatório; anomalia de outro cliente ⇒ 404 |
| `escopo` | `episodio` (padrão) ou `leitura` |
| `intervaloMin` | opcional, padrão 5: mais que isto entre leituras anômalas começa outro episódio (a regra do `episodiosAnomalia.ts`) |

**O que precisa ser gravado.** Hoje a API grava a nota e a mensagem, mas **não** grava quais detectores dispararam, a faixa, a relação nem a hora da leitura. A migration `T47_DetalheTecnico` acrescenta uma tabela com o detalhe de cada leitura **anômala**, gravado depois da decisão; falha nessa gravação não muda a decisão nem a resposta. Anomalia anterior a isso vem com `detalheDisponivel: false`. O gráfico e o estado dos equipamentos são lidos do Bridge na hora da consulta.

Resposta **200**:

```json
{
  "id": 18234,
  "clienteId": "PK2",
  "escopo": "episodio",
  "detalheDisponivel": true,
  "unidadesDisponiveis": true,
  "tag": { "tagName": "PK2.TAG25", "descricao": "Vazão de recalque", "tipo": null, "unidade": "m3/h", "unidadeCatalogo": "m3/h x10", "equipamento": "Estação de recalque" },
  "ehAnomalia": true,
  "dataHoraLeitura": "2026-12-07T10:32:00",
  "dataDeteccao": "2026-12-07T10:32:06",
  "episodio": {
    "inicio": "2026-12-07T10:30:00", "fim": "2026-12-07T10:38:00", "emAndamento": false,
    "leituras": 9, "idPrimeira": 18190, "idMaisRecente": 18390, "notaMaxima": 100
  },
  "mensagem": "Vazão de recalque: 105 m3/h, em média 13,65 m3/h abaixo do esperado por Potência ativa da estação e Pressão de recalque (tolerância 6,15 m3/h).",
  "nota": 100,
  "notaMinima": 60,
  "notaMedia": 42.3,
  "origemDecisao": "regra",
  "medido": { "valor": 105.0, "unidade": "m3/h", "texto": "105 m3/h", "leitura": 1050 },
  "faixaNormal": {
    "origem": "perfil",
    "estado": null,
    "minimo": { "valor": 99.0, "unidade": "m3/h", "texto": "99 m3/h", "leitura": 990 },
    "maximo": { "valor": 131.0, "unidade": "m3/h", "texto": "131 m3/h", "leitura": 1310 },
    "media": { "valor": 115.0, "unidade": "m3/h", "texto": "115 m3/h", "leitura": 1150 },
    "posicao": "dentro",
    "frase": "105 m3/h está dentro da faixa normal da tag (99 a 131 m3/h)."
  },
  "detectores": [
    { "id": "relacaoTags", "nome": "Relação entre tags", "grupo": "regra", "disparou": true, "nota": 100, "peso": null,
      "leiturasQueDisparou": 9, "primeiroDisparo": "2026-12-07T10:30:00",
      "frase": "Medido 13,65 m3/h abaixo do esperado (média de 10 min); a tolerância é 6,15 m3/h." },
    { "id": "levelShift", "nome": "Mudança de patamar", "grupo": "media", "disparou": true, "nota": 74.2, "peso": 0.10,
      "leiturasQueDisparou": 6, "primeiroDisparo": "2026-12-07T10:33:00",
      "frase": "O patamar passou de 118,2 m3/h para 105,4 m3/h." },
    { "id": "zScore", "nome": "Z-Score", "grupo": "media", "disparou": false, "nota": 31.0, "peso": 0.15,
      "leiturasQueDisparou": 0, "primeiroDisparo": null,
      "frase": "1,9 desvios da média; o limite é 3." }
  ],
  "relacoes": [
    {
      "relacaoId": 3,
      "nome": "Vazão pela potência e pressão (só B-01)",
      "decisiva": true,
      "confirmada": true,
      "esperado": { "valor": 118.65, "unidade": "m3/h", "texto": "118,65 m3/h", "leitura": 1186.5 },
      "medido": { "valor": 105.0, "unidade": "m3/h", "texto": "105 m3/h", "leitura": 1050 },
      "desvioMedio": { "valor": -13.65, "unidade": "m3/h", "texto": "-13,65 m3/h", "leitura": -136.5 },
      "tolerancia": { "valor": 6.15, "unidade": "m3/h", "texto": "6,15 m3/h", "leitura": 61.5 },
      "janelaMinutos": 10,
      "persistenciaMinutos": 3,
      "entradas": [
        { "tagName": "PK2.TAG33", "descricao": "Potência ativa da estação", "medido": { "valor": 25.0, "unidade": "kW", "texto": "25 kW", "leitura": 250 } },
        { "tagName": "PK2.TAG24", "descricao": "Pressão de recalque", "medido": { "valor": 4.5, "unidade": "bar", "texto": "4,5 bar", "leitura": 450 } }
      ],
      "condicao": [
        { "tagName": "PK2.TAG42", "equipamento": "Bomba B-01", "rotulo": "Operando", "leitura": 2 },
        { "tagName": "PK2.TAG43", "equipamento": "Bomba B-02", "rotulo": "Parada", "leitura": 0 }
      ],
      "frase": "Com Potência ativa da estação em 25 kW e Pressão de recalque em 4,5 bar, o esperado é 118,65 m3/h (± 6,15 m3/h); foi medido 105 m3/h."
    }
  ],
  "regras": [
    {
      "regra": "faixaValida", "nome": "Faixa válida", "disparou": false,
      "medido": { "valor": 105.0, "unidade": "m3/h", "texto": "105 m3/h", "leitura": 1050 },
      "limites": [
        { "nome": "Mínimo do instrumento", "texto": "0 m3/h", "leitura": 0 },
        { "nome": "Máximo do instrumento", "texto": "150 m3/h", "leitura": 1500 }
      ],
      "frase": "105 m3/h está dentro da escala do instrumento (0 a 150 m3/h)."
    }
  ],
  "equipamentos": [
    { "tagName": "PK2.TAG42", "equipamento": "Bomba B-01", "leitura": 2, "rotulo": "Operando", "anomalo": false, "dataHora": "2026-12-07T10:32:00" },
    { "tagName": "PK2.TAG43", "equipamento": "Bomba B-02", "leitura": 0, "rotulo": "Parada", "anomalo": false, "dataHora": "2026-12-07T10:32:00" },
    { "tagName": "PK2.TAG45", "equipamento": "Válvula de entrada XV-01", "leitura": null, "rotulo": null, "anomalo": null, "dataHora": null }
  ],
  "outrasTags": [
    { "tagName": "PK2.TAG22", "descricao": "Nível do reservatório", "idAnomalia": 18236, "nota": 100,
      "mesmoMinuto": true, "inicio": "2026-12-07T10:31:00",
      "mensagem": "Nível caindo mais do que a entrada e a saída explicam." }
  ],
  "serie": {
    "disponivel": true,
    "unidade": "m3/h",
    "inicio": "2026-12-07T09:30:00",
    "fim": "2026-12-07T10:48:00",
    "pontos": [
      { "dataHora": "2026-12-07T10:28:00", "valor": 118.1, "leitura": 1181, "anomalia": false },
      { "dataHora": "2026-12-07T10:29:00", "valor": 117.9, "leitura": 1179, "anomalia": false },
      { "dataHora": "2026-12-07T10:30:00", "valor": 105.6, "leitura": 1056, "anomalia": true },
      { "dataHora": "2026-12-07T10:31:00", "valor": 105.2, "leitura": 1052, "anomalia": true },
      { "dataHora": "2026-12-07T10:32:00", "valor": 105.0, "leitura": 1050, "anomalia": true }
    ],
    "faixas": [
      { "inicio": "2026-12-07T09:30:00", "fim": "2026-12-07T10:48:00", "minimo": 99.0, "maximo": 131.0, "media": 115.0, "origem": "perfil", "estado": null }
    ],
    "esperado": []
  }
}
```

Quando o normal depende do regime, muda só o bloco `faixaNormal` (exemplo da TAG28):

```json
{
  "origem": "regime",
  "estado": {
    "chave": "TAG43=2|TAG42=0|TAG46=450",
    "texto": "Bomba B-02 = Operando; Bomba B-01 diferente de Operando; TAG46 diferente de 3,8 bar",
    "amostras": 412
  },
  "minimo": { "valor": 16.9, "unidade": "A", "texto": "16,9 A", "leitura": 169 },
  "maximo": { "valor": 18.7, "unidade": "A", "texto": "18,7 A", "leitura": 187 },
  "media": { "valor": 17.8, "unidade": "A", "texto": "17,8 A", "leitura": 178 },
  "posicao": "acima",
  "frase": "19,6 A está acima da faixa normal com Bomba B-02 = Operando; Bomba B-01 diferente de Operando; TAG46 diferente de 3,8 bar (16,9 a 18,7 A)."
}
```

| Campo | Regra |
|---|---|
| `tag.equipamento` | o do contexto da tag; senão, o vínculo em Equipamentos; senão, o da regra de estado da própria tag. `null` sem nenhum |
| `medido`, `faixaNormal`, `relacoes`, `regras` | da leitura do `id` pedido |
| `detectores` | no episódio, somam as leituras dele (`leiturasQueDisparou`, `primeiroDisparo`; `nota` = a maior). Em `leitura`, só aquela. Detector não aplicável não aparece. Ordem: disparou primeiro, depois maior nota |
| `origemDecisao` | `regra`, `media` ou `regra_e_media`; `null` se a decisão veio de outro caminho |
| `faixaNormal.estado` | `null` fora do regime. "Diferente de" aparece quando o mapa do regime junta os outros valores num só: a IA não sabe qual deles era |
| `episodio` | `null` no `escopo=leitura`; olha até 24 h para cada lado. A série também mostra no máximo 24 h |
| `notaMedia` | média ponderada dos detectores do grupo média; `null` em tag "só regras" |
| `faixaNormal` | `null` em tag "só regras", digital ou sem perfil. Não confundir com a faixa do instrumento, que é a regra `faixaValida`. `origem`: `perfil`, `regime` ou `comportamento`; `posicao`: `abaixo`, `dentro`, `acima` |
| `relacoes` | `[]` sem relação; a primeira é a `decisiva`. Nesta versão vem só a decisiva, a única com esperado e desvio gravados |
| `regras` | as outras regras que avaliaram a leitura, disparadas ou não. `regra`: `valorCongelado`, `contadorVida`, `estadoEquipamento`, `faixaValida`, `balancoMassa` |
| `equipamentos` | todos os estados cadastrados do cliente, no minuto da leitura; campos `null` se não houver leitura |
| `outrasTags` | no `escopo=leitura`, as que alarmaram no mesmo minuto; no `episodio`, as que alarmaram em qualquer minuto dele, com `mesmoMinuto` em relação à leitura pedida. Sem a própria tag; até 50 |
| `serie` | 60 min antes do início até 10 min depois do fim (ou até agora). Bridge fora ou sem dados ⇒ `disponivel: false` e listas vazias; o resto da resposta vem normal |
| `serie.faixas` | trechos seguidos. Na primeira versão, a faixa de cada leitura **anômala** é a gravada; fora delas vale a faixa da leitura pedida. Em tag com regime, o trecho antes do episódio é, portanto, uma aproximação |
| `serie.esperado` | reservado para a linha do esperado pela relação (`{ dataHora, valor }`); vem vazio em 7/12 |
| `mensagem` | específica, em escala de engenharia, **sem "Risco"** e sem ações recomendadas |

Com `detalheDisponivel: false` (anomalia antiga): `detectores`, `relacoes` e `regras` vazios, `faixaNormal`, `notaMedia`, `origemDecisao` e `dataHoraLeitura` nulos e `mensagem` sem a parte do "Risco". `equipamentos`, `outrasTags` e `serie` vêm pela `dataDeteccao`.

| Status | `motivo` |
|---|---|
| 400 | `cliente_obrigatorio`, `escopo_invalido`, `intervalo_invalido` (de 1 a 1440) |
| 404 | `anomalia_nao_encontrada` (não existe, é de outro cliente ou a leitura não é anomalia) |

---

## D. Desativar, reativar e apagar tag

### D.1 Desativar e reativar

`POST /api/tags/configurar` (rota de hoje, sem mudança):

```json
{ "clienteId": "PK2", "tagName": "PK2.TAG22", "iaAtiva": false }
```

- `false` desativa, `true` reativa. Numa tag cadastrada só muda o `iaAtiva`: perfil, regras, relações, contexto e anomalias ficam.
- Vale no próximo ciclo da IA (cerca de 1 minuto): a tag desativada não é lida nem avaliada. As anomalias que ela já tem continuam na tela.
- Uma tag desativada continua servindo de **entrada** para as outras (regime, relação, balanço): isso vem do histórico do Bridge, não do cadastro.
- **200** `{ "mensagem": "Configuração atualizada com sucesso." }`.
- **Atenção:** a rota cria a tag que não existe. Envie `clienteId` e `tagName` exatamente como vieram do `GET /api/tags` e sempre com `iaAtiva` (ausente vale `true`).
- A tela **Cadastrar tags** envia `iaAtiva: true`: cadastrar de novo uma tag desativada a reativa.

Situação atual: `iaAtiva` no `GET /api/tags`, e `monitoramentoIa` no `GET /api/tags/visao-cliente` (**mudou:** vinha sempre `true`; agora é `false` na tag desativada).

### D.2 Apagar

`DELETE /api/tags/{clienteId}/{tagName}` (a rota já existia e apagava sem conferir).

- Só apaga a tag que não tem **nada** no banco. Confere e apaga na mesma transação. Não apaga nem altera nenhuma outra tabela.
- `tagName` exato, como no `GET /api/tags`.

**200** `{ "mensagem": "Configuração removida." }`

**409**, e nada muda:

```json
{
  "erro": "A tag não pode ser apagada: já tem configuração ou histórico. Para tirá-la da IA, desative.",
  "motivo": "tag_em_uso",
  "itens": [
    { "tipo": "perfil", "quantidade": 1, "frase": "Perfil treinado" },
    { "tipo": "relacao", "quantidade": 2, "frase": "Usada na relação de PK2.TAG34, PK2.TAG36" },
    { "tipo": "contexto", "quantidade": 1, "frase": "Contexto da tag (tipo, equipamento, descrição)" },
    { "tipo": "anomalia", "quantidade": 12, "frase": "12 anomalias registradas" }
  ]
}
```

A tela mostra as `frase` na ordem em que vêm e oferece **Desativar**. O mesmo `tipo` pode vir duas vezes: o que é da tag e o uso por outras tags.

| Grupo | `tipo` |
|---|---|
| Perfil e treino | `perfil`, `perfilVersao`, `modelo`, `janelaTreinamento`, `comportamento` |
| Regras | `contadorVida`, `estadoEquipamento`, `faixaValida`, `valorCongelado`, `somenteEvidenciaIndependente`, `balancoMassa`*, `regime`* |
| Relações | `relacao`*, `relacaoVersao` |
| Contexto e vínculos | `contexto`, `dependencia`, `equipamento`, `processo`, `grupo` |
| Histórico | `anomalia`, `leitura` (leitura normal analisada), `feedback` |

\* também quando a tag só é usada por outra. Item inativo conta.

**404** `tag_nao_cadastrada`.

---

## E. Treino do perfil: o período por estado do regime (07/12/2026; BACKLOG 24 (b))

Situação: **implementado na branch `feat/treino-por-estado`, sem merge** (o merge fica para depois da medição de 08/12).

A simulação do treino por período (`POST /api/tags/treinar-perfil` com `inicio` e `fim`) ganha **um campo**: `estadosRegime`. Todo o resto da resposta é igual. O campo só informa: não entra no candidato, no carimbo, no `simulacaoId` nem no que é gravado, e não muda nenhuma decisão de anomalia.

- **`null`**: a tag não tem regime ativo, ou a simulação foi bloqueada (400).
- **Estados:** a IAApi separa os pontos do período pelos estados do regime da tag, com as **mesmas regras da detecção**: lag, tolerância de alinhamento, mapas e componentes. Os componentes 2..N só entram com o regime combinado ligado, como na detecção.
- **Pontos sem estado:** um ponto sem leitura da tag de regime dentro da tolerância fica fora de todos os estados e é contado em `pontosSemEstado`.

```json
"estadosRegime": {
  "componentes": ["TAG42", "TAG43", "TAG46"],
  "minimoAmostrasPorRegime": 30,
  "pontosSemEstado": 8,
  "estados": [
    { "chave": "TAG42=2|TAG43=0|TAG46=450", "pontos": 820, "minutos": 820,
      "p5": 45.0, "mediana": 45.2, "p95": 45.4, "pontosRemovidosIqr": 1, "avisos": [] },
    { "chave": "TAG42=2|TAG43=2|TAG46=450", "pontos": 20, "minutos": 20,
      "p5": 50.0, "mediana": 50.2, "p95": 50.4, "pontosRemovidosIqr": 0,
      "avisos": [ { "codigo": "estado_poucas_amostras", "chave": "TAG42=2|TAG43=2|TAG46=450",
                    "mensagem": "O estado TAG42=2|TAG43=2|TAG46=450 tem 20 pontos no período; a detecção exige 30 nas últimas 24 h para usar o regime.",
                    "valor": 20, "limite": 30 } ] }
  ],
  "avisos": [
    { "codigo": "estado_ausente", "chave": "TAG42=2|TAG43=2|TAG46=380",
      "mensagem": "O estado TAG42=2|TAG43=2|TAG46=380 não aparece no período. Se ele acontecer na operação, este treino não tem referência para ele.",
      "valor": 0, "limite": 30 }
  ],
  "erro": null
}
```

| Campo | Significado |
|---|---|
| `componentes` | tags de regime, na ordem (1 = a do cadastro do regime) |
| `minimoAmostrasPorRegime` | o mínimo de pontos do estado nas 24 h para a detecção usar o regime (do cadastro do regime) |
| `pontosSemEstado` | pontos do período sem leitura da tag de regime dentro da tolerância |
| `estados[]` | um por estado que aparece, do mais frequente para o menos |
| `estados[].chave` | `TAG=valor` de cada componente, separados por `\|`. Usa o valor do mapa; sem mapa, o valor lido. Mesmo formato da chave do regime combinado (`regimeKey` do diagnóstico da IA) |
| `pontos` / `minutos` | leituras da tag no estado / minutos de relógio distintos |
| `p5`, `mediana`, `p95` | faixa da tag no estado, na escala da leitura (a mesma do `candidato`), antes do IQR |
| `pontosRemovidosIqr` | quantos pontos o IQR do treino tiraria **se fosse aplicado só neste estado**. `null` com menos de 10 pontos. Comparar com o `pontosRemovidos` do candidato (IQR no período inteiro) mostra o que o IQR global tira de um estado legítimo |
| `estados[].avisos` | `estado_poucas_amostras` quando `pontos` < `minimoAmostrasPorRegime` |
| `avisos[].chave`, `estados[].avisos[].chave` | chave do estado a que o aviso se refere, no formato de `estados[].chave`; sempre preenchida (07/12). Os avisos da seção têm `codigo`, `chave`, `mensagem`, `valor` e `limite`; os da lista principal da simulação não mudam |
| `avisos` | `estado_ausente` para cada estado possível pelos mapas que não aparece no período. Só quando todos os componentes têm mapa; sem mapa não há lista de estados possíveis. É a combinação de todos os valores dos mapas: algumas podem não existir na operação (por exemplo, as duas bombas paradas), e a tela mostra todas |
| `erro` | a seção não pôde ser calculada: tag de regime proibida (rótulo), falha ao ler a tag de regime ou cadastro inválido. O resto da simulação vale do mesmo jeito, e `estados` e `avisos` vêm `[]` |

**Na tela (sugestão):** uma tabela abaixo do gráfico, com uma linha por estado (chave, minutos, faixa p5–p95, mediana e removidos pelo IQR) e os avisos em destaque. Os avisos da seção **não** entram na lista principal de avisos da simulação, nem na confirmação de gravar. Ficam só nesta tabela.

**Custo:** com regime ativo, a simulação faz uma consulta a mais ao Bridge por tag de regime (3 no PK2 com o regime combinado), no mesmo período.

---

## F. Apagar relação entre tags (07/12/2026; BACKLOG 48)

Situação: **implementado na branch `feat/apagar-relacao`, sem merge**. Não precisa de migration.

```
DELETE /api/relacoes-tags/{clienteId}/{id}?carimboAtual=<carimbo que a tela mostrou>
```

- **Só relação inativa.** Com a relação ativa, a resposta é 409 `relacao_ativa`. A tela desativa antes (`PATCH …/{id}/desativar`) e apaga depois, com o carimbo novo que a desativação devolve.
- **O que "apagar" faz:**
  - a relação sai da lista (`GET /api/relacoes-tags/{clienteId}`), e `GET …/{id}` passa a dar 404;
  - o nome fica livre para uma relação nova da mesma tag;
  - ela não pode mais ser ativada, restaurada nem recalibrada (`relacaoId` na simulação dá o bloqueio `relacao_inexistente`).
- **O que é guardado:** a linha inteira vai para o histórico de versões da relação, com `origem = "apagada"` e o mesmo id. O id nunca é reaproveitado por outra relação.
- **A detecção não muda:** ela só usa relações ativas, e só a relação inativa pode ser apagada.
- **Anomalias antigas:** o detalhe técnico é capturado no momento da decisão, então continua explicável depois do apagar.

**200**

```json
{ "mensagem": "Relação apagada. O registro fica guardado no histórico.", "acao": "apagado",
  "clienteId": "PK2", "id": 6, "tagName": "PK2.TAG25", "nome": "TAG25 so B-02", "versaoId": 41 }
```

| Código | `motivo` | Quando |
|---|---|---|
| 400 | — | sem `carimboAtual` |
| 404 | `relacao_inexistente` | id de outro cliente, inexistente ou já apagado |
| 409 | `relacao_ativa` | a relação está ativa: desativar antes |
| 409 | `relacao_mudou` | o carimbo não é o atual (a relação mudou desde a leitura): atualizar a tela |

**Na tela (sugestão):** um botão "Apagar" só nas relações inativas, com confirmação ("A relação sai da lista e o nome fica livre. O registro fica no histórico.").

**Recalibrar com a relação inativa:** continua como hoje, pela simulação com `relacaoId`. A tela pode mostrar o botão Recalibrar também nas inativas; a API já aceita. Aplicar a prévia grava a relação ativa (sem mudança).

---

## Limites conhecidos

1. **Ligar e desligar detector não é pela tela.** As seis chaves de regra são lidas na subida da API (o `Subir-Demo.ps1` liga para o PK2). A importação grava as regras e o painel mostra o que está ligado.
2. **Tipo e regime mudam a detecção** das tags importadas. O efeito com o arquivo da demo precisa ser medido no replay antes de 7/12.
3. **A `mensagem` do sino** (`GET /api/anomalias`) deixa de trazer "Risco" nas anomalias novas. As já gravadas não mudam.
4. O replay (`--regras`) aceita o arquivo com `tiposTag`, `equipamentosTag` e `regimes`, avisa e não as usa (para medir: `--tipo-representacao` e `--regime`). O `cadastrar-regras` recusa o arquivo com essas seções.

## Decisões (confirmadas em 01/12)

| # | Pergunta | Decisão |
|---|---|---|
| 1 | Tag do arquivo não cadastrada: erro ou aviso? | Aviso, e só aquela entrada fica de fora |
| 2 | Equipamento citado que não existe (banco vazio) | Criar junto, mostrando na prévia |
| 3 | Seção ausente no arquivo, ao reimportar | Não mexe. `[]` tira tudo |
| 4 | Item que sai | Apaga a linha; `arquivoAnterior` permite desfazer |
| 5 | Tabela nova para o detalhe técnico (migration) | Sim; sem ela não há como saber depois quem disparou |
| 6 | Tirar o "Risco" também da mensagem do sino | Sim, só nas anomalias novas |
