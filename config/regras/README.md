# Cadastro de regras por tag do PK2 (CP300, simulador)

`regras_PK2.json` é o cadastro das regras por tag do cliente PK2 usado no replay offline (`--regras`). As medições das tarefas 43, 44 e 45 usaram esse arquivo.

- **Origem:** cópia byte a byte de `dados/27_2/estado/regras_PK2.json` (pasta `dados/`, fora do git), feita em 26/11/2026. SHA-256 com fim de linha LF, como está no git: `25230838835f0592988d53ca6fa1c1c4654a71179414ae6341ccd91eeaf3845d`. Com `core.autocrlf = true`, o arquivo pode sair com CRLF no checkout, e então o hash no disco muda.
- **T45.5 (26/11/2026):** acrescentado `rotulosEstados` nas TAG42/43/45 (seção `estadoEquipamento`). Desde então este arquivo **difere** da cópia em `dados/27_2/estado/`. SHA-256 com LF: `c8b70db59ca53890c4f1625ff700db8aff439a0389a15d141a05bdb863552001`.
- **Daqui em diante, edite este arquivo.** A cópia em `dados/27_2/estado/` fica como estava, porque os registros das medições antigas (`dados/27_2/*/comandos*.txt`) apontam para ela.
- **Comentários dentro do JSON:** os caminhos relativos (por exemplo `../relacao/regras_PK2_antes_45.json`) são da pasta original, `dados/27_2/estado/`.
- **Tudo vem do simulador:** nada foi validado em planta. Os documentos do CLP citados estão em `Docs/Simulador/`.

## Origem de cada seção

| Seção | Tags | De onde vêm os valores | Situação |
|---|---|---|---|
| `contadorVida` | TAG40 | Dicionário do CLP (`Docs/Simulador/Tags_CP300_SIM_ANOMALIAS.csv`), W39 (HBT): 0…59999, +1 por publicação de 1 s, ou seja, +60 por minuto. Tolerância e janela são os padrões da chave. BACKLOG 43, A2. | conforme o dicionário |
| `estadoEquipamento` | TAG42 (B-01), TAG43 (B-02), TAG45 (XV-01) | Dicionário do CLP, W41, W42 e W44. Só o estado 4 (Falha) está cadastrado como anômalo; 5 (Manutenção) não é anomalia de processo. BACKLOG 43, A3. **`rotulosEstados` (T45.5):** todos os valores do mesmo dicionário (bombas: 0 Parada, 1 Partindo, 2 Operando, 3 Parando, 4 Falha, 5 Manutenção; XV-01: 0 Fechada, 1 Abrindo, 2 Aberta, 3 Fechando, 4 Falha), só para a tela; a detecção não lê. "Manutenção" com acento (o CSV grafa "Manutencao"). | conforme o dicionário. O estado 4 da TAG43 e da TAG45 nunca ocorreu nos CSVs: sem medida |
| `faixaValida` | TAG22–TAG37 | Escalas de **fábrica** comentadas no programa do CLP (`Docs/Simulador/SIM_ANOMALIAS_CP300.c`, entradas analógicas e F5 RLO/RHI), convertidas para a unidade da tag no PSi4. "Mínimo indica falha" só onde o próprio CLP trata 0 como falha (MAQUINA_3, estado 11). BACKLOG 43, A4 (TAG22–TAG33) e A5 (TAG34–TAG37). | **a confirmar no CLP** |
| `somenteEvidenciaIndependente` | TAG34–TAG37 | Decisão da responsável (24/11): essas tags são avaliadas só por valor congelado e faixa válida. BACKLOG 43, A5. | decisão de produto |
| `balancoMassa` | TAG22 (nível; entra TAG26, sai TAG25) | O coeficiente vem da física do programa do CLP (reservatório de 50 m³ na escala 0–1000; 1/30) e foi conferido no período normal de 12/11 15:00 a 13/11 15:00. Tolerância de 6 σ e salto de 8 σ, calculados nesse período. Valores aprovados em 25/11. BACKLOG 44. | **a confirmar na planta**; `nivelMaximoAplicavel` vazio **a confirmar no CLP** |
| `relacoesTags` | TAG25 (prevista por TAG33 e TAG24, uma linha por estado das bombas) | `regras_fixadas.json` da conferência de 25/11 (família A). Na demo, a relação é criada pela tela (`api/relacoes-tags`). BACKLOG 45. | **exemplo só para o replay** |

## O que está "a confirmar no CLP"

1. **Faixas válidas das TAG22–TAG37:** os valores do arquivo são as escalas de fábrica. As escalas reais estão nos registradores RLO/RHI do CLP. Até a conferência, toda linha da seção leva a observação "valor de fábrica, a confirmar no CLP".
2. **Balanço de massa, `nivelMaximoAplicavel`:** o dicionário do CLP não traz o valor do LSH. O campo fica vazio, então a regra vale em todo o nível. O conjunto da regra (coeficiente, tolerância e salto) também fica "a confirmar na planta".

## Uso

```powershell
# Replay offline (SQLite em memória, sem Bridge): as regras só valem com a chave de cada uma.
dotnet run --project tools/Cp300OfflineReplay -- --regras config/regras/regras_PK2.json --detector-estado --detector-faixa ...
```

O `cadastrar-regras` **recusa este arquivo inteiro** enquanto ele tiver a seção `relacoesTags` (decisão 3 da 45.P: as relações são criadas e versionadas pela API). Para cadastrar as outras seções num banco, use uma cópia sem `relacoesTags`. Detalhes no `tools/Cp300OfflineReplay/README.md`, §2.7.
