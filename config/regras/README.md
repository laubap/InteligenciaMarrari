# Cadastro de regras por tag do PK2 (CP300, simulador)

`regras_PK2.json` é o cadastro das regras por tag do cliente PK2 usado no replay offline (`--regras`). As medições das tarefas 43, 44 e 45 usaram esse arquivo.

- **Origem:** cópia byte a byte de `dados/27_2/estado/regras_PK2.json` (pasta `dados/`, fora do git), feita em 26/11/2026. SHA-256 com fim de linha LF, como está no git: `25230838835f0592988d53ca6fa1c1c4654a71179414ae6341ccd91eeaf3845d`. Com `core.autocrlf = true`, o arquivo pode sair com CRLF no checkout, e então o hash no disco muda.
- **T45.5 (26/11/2026):** acrescentado `rotulosEstados` nas TAG42/43/45 (seção `estadoEquipamento`). Desde então este arquivo **difere** da cópia em `dados/27_2/estado/`. SHA-256 com LF: `c8b70db59ca53890c4f1625ff700db8aff439a0389a15d141a05bdb863552001`.
- **T46.3a (26/11/2026):** acrescentadas à `relacoesTags` as 4 relações dinâmicas de temperatura (TAG34/TAG36 ← TAG27², TAG35/TAG37 ← TAG28², com τ e descontinuidade por queda), com os valores da conferência da tarefa 46. Cópia anterior: `dados/27_2/t46_3a/regras_PK2_antes_T46_3a.json` (o arquivo da T45.5). SHA-256 com LF: `e728ce2e5bc6e3d00f560497b567c5ba56a6a451e7d8984f043b75aa2c20cbd5`.
- **Daqui em diante, edite este arquivo.** A cópia em `dados/27_2/estado/` fica como estava, porque os registros das medições antigas (`dados/27_2/*/comandos*.txt`) apontam para ela.
- **Comentários dentro do JSON:** os caminhos relativos (por exemplo `../relacao/regras_PK2_antes_45.json`) são da pasta original, `dados/27_2/estado/`.
- **Tudo vem do simulador:** nada foi validado em planta. Os documentos do CLP citados estão em `Docs/Simulador/`.

## `tecnica_PK2_demo.json` (importação técnica da demo, 01/12/2026)

Arquivo para a tela de importação (`Docs/CONTRATO_TELAS_DEMO.md`, A). SHA-256 com LF: `0f7c031d7a4c344dad13586a70c400927de1b73022905b4e92f19f41d9f096e2` (o da medição abaixo era `3a3c8642…471b`, sem `equipamentosTag`; as outras seções são as mesmas). Montado sem olhar resultado:

- **Regras:** copiadas do `regras_PK2.json` sem mudança. Sem `relacoesTags`: as relações são criadas pela tela. **Se uma regra mudar no `regras_PK2.json`, mudar aqui também.**
- **`tiposTag`:** dicionário do CLP. TAG40 contador; TAG42, TAG43 e TAG45 digital. São os mesmos tipos das medições.
- **`equipamentosTag` (01/12):** pelo dicionário do CLP, sem olhar resultado; só para as telas. Motores M-01/M-02 = Bomba B-01/B-02. **Inferências a confirmar:** TAG22 e TAG26 (vazão de entrada) no Reservatório; TAG23, TAG24, TAG25 e TAG33 na Estação de bombeamento; TAG40 (heartbeat) no CLP CP300.
- **`regimes`:** os 8 do `ia_config.db` (RC-12, cadastrados em 19/11), lidos de uma cópia em 01/12.
- **Medição no replay (01/12, `dados/27_2/demo_0712/saida_20261201_143507`, pré-registro em `demo_0712.sha256`), contra a `c27`:** CSV igual byte a byte em 30/11 14:30–16:20 (2.220 leituras) e em 27/11 09:00–16:53 (9.480), nas duas comparações: com as 7 relações dos dois lados e sem relações dos dois lados. Sem as relações, o arquivo perde os alarmes que só elas dão: 14 min da TAG25 em 30/11; em 27/11, 65 da TAG34, 33 da TAG35 e 32 da TAG37.

## Origem de cada seção

| Seção | Tags | De onde vêm os valores | Situação |
|---|---|---|---|
| `contadorVida` | TAG40 | Dicionário do CLP (`Docs/Simulador/Tags_CP300_SIM_ANOMALIAS.csv`), W39 (HBT): 0…59999, +1 por publicação de 1 s, ou seja, +60 por minuto. Tolerância e janela são os padrões da chave. BACKLOG 43, A2. | conforme o dicionário |
| `estadoEquipamento` | TAG42 (B-01), TAG43 (B-02), TAG45 (XV-01) | Dicionário do CLP, W41, W42 e W44. Só o estado 4 (Falha) está cadastrado como anômalo; 5 (Manutenção) não é anomalia de processo. BACKLOG 43, A3. **`rotulosEstados` (T45.5):** todos os valores do mesmo dicionário (bombas: 0 Parada, 1 Partindo, 2 Operando, 3 Parando, 4 Falha, 5 Manutenção; XV-01: 0 Fechada, 1 Abrindo, 2 Aberta, 3 Fechando, 4 Falha), só para a tela; a detecção não lê. "Manutenção" com acento (o CSV grafa "Manutencao"). | conforme o dicionário. O estado 4 da TAG43 e da TAG45 nunca ocorreu nos CSVs: sem medida |
| `faixaValida` | TAG22–TAG37 | Escalas de **fábrica** comentadas no programa do CLP (`Docs/Simulador/SIM_ANOMALIAS_CP300.c`, entradas analógicas e F5 RLO/RHI), convertidas para a unidade da tag no PSi4. "Mínimo indica falha" só onde o próprio CLP trata 0 como falha (MAQUINA_3, estado 11). BACKLOG 43, A4 (TAG22–TAG33) e A5 (TAG34–TAG37). | **a confirmar no CLP** |
| `somenteEvidenciaIndependente` | TAG34–TAG37 | Decisão da responsável (24/11): essas tags são avaliadas só por valor congelado e faixa válida. BACKLOG 43, A5. | decisão de produto |
| `balancoMassa` | TAG22 (nível; entra TAG26, sai TAG25) | O coeficiente vem da física do programa do CLP (reservatório de 50 m³ na escala 0–1000; 1/30) e foi conferido no período normal de 12/11 15:00 a 13/11 15:00. Tolerância de 6 σ e salto de 8 σ, calculados nesse período. Valores aprovados em 25/11. BACKLOG 44. | **a confirmar na planta**; `nivelMaximoAplicavel` vazio **a confirmar no CLP** |
| `relacoesTags` | TAG25 (prevista por TAG33 e TAG24, uma linha por estado das bombas) | `regras_fixadas.json` da conferência de 25/11 (família A). Na demo, a relação é criada pela tela (`api/relacoes-tags`). BACKLOG 45. | **exemplo só para o replay** |
| `relacoesTags` (T46.3a) | TAG34 e TAG36 (previstas pela TAG27²), TAG35 e TAG37 (pela TAG28²); relação dinâmica com τ e descontinuidade por queda | Conferência da tarefa 46 (`dados/27_2/temperatura_carga/aprendido_P1P2.json`, `aprender.py`, períodos normais P1 09/11 12:30–10/11 12:30 e P2 12/11 15:00–13/11 15:00): coef = b/100 (o script usa a corrente em A); tolerância de 6 σ das médias de 10 min; σ do passo de 1 min e queda de 8 σ pelo `medir_queda.py`. Os mesmos valores do teste da T46.2. BACKLOG 46. | **exemplo só para o replay**; a regra de queda foi escolhida depois de ver o reinício do simulador: **validação cega pendente (46.V)** |

## O que está "a confirmar no CLP"

1. **Faixas válidas das TAG22–TAG37:** os valores do arquivo são as escalas de fábrica. As escalas reais estão nos registradores RLO/RHI do CLP. Até a conferência, toda linha da seção leva a observação "valor de fábrica, a confirmar no CLP".
2. **Balanço de massa, `nivelMaximoAplicavel`:** o dicionário do CLP não traz o valor do LSH. O campo fica vazio, então a regra vale em todo o nível. O conjunto da regra (coeficiente, tolerância e salto) também fica "a confirmar na planta".

## Uso

```powershell
# Replay offline (SQLite em memória, sem Bridge): as regras só valem com a chave de cada uma.
dotnet run --project tools/Cp300OfflineReplay -- --regras config/regras/regras_PK2.json --detector-estado --detector-faixa ...
```

O `cadastrar-regras` **recusa este arquivo inteiro** enquanto ele tiver a seção `relacoesTags` (decisão 3 da 45.P: as relações são criadas e versionadas pela API). Para cadastrar as outras seções num banco, use uma cópia sem `relacoesTags`. Detalhes no `tools/Cp300OfflineReplay/README.md`, §2.7.
