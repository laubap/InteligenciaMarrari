# -*- coding: utf-8 -*-
# Injecoes ao vivo IA x CLP de 08/12 (so a 10) e 09/12 (pre-registro: PREREGISTRO.md desta pasta; hashes em injecoes_0912.sha256).
# SO LEITURA e SO RELATO: le o log da IAApi (decisao de cada leitura) e o historico do Bridge (gabarito TAG61-TAG73,
# estados TAG42/TAG43, alarmes do CLP TAG48/TAG49). Nao escreve em nada; sem criterio de aprovacao.
#
# Uso (da raiz do repositorio):
#   python -I dados/27_2/injecoes_0912/medir_injecoes_0912.py <log da IAApi> <inicio ISO> <fim ISO> [url do Bridge]
#   ex.: ... dados/logs/iaapi_20261209_0900.log 2026-12-09T09:00 2026-12-09T18:00
#   Uma rodada por dia (cada dia tem o log da sua sessao da demo); as duas so depois da ultima injecao de 09/12.
#
# Definicoes (fixadas antes do dado; ver PREREGISTRO.md):
#   - injecao = bloco de minutos com o codigo da falha num slot (TAG61/65/69); alvo = TAG62/66/70 no 1o minuto;
#   - tags da falha = placar_mapa_0912.json desta pasta (copia do mapa da ferramenta com 03, 05 e 10 corrigidas pelo codigo
#     do simulador; ALVO.* e OUTRA.* resolvidos pela bomba alvo, mesma regra do placar). O mapa da ferramenta
#     (tools/Cp300OfflineReplay/placar_falhas_cp300.json) da uma categoria secundaria, so relatada;
#   - P21: tag da falha com alarme da IA nos 20 min antes do inicio fica EXCLUIDA (relatada);
#   - IA1 = 1a leitura (minuto da leitura) com alarme numa tag da falha nao excluida, em [inicio, fim + 10];
#     IA3 = 1a leitura em que uma dessas tags completa 3 leituras avaliadas seguidas com alarme;
#   - CLP = 1o minuto em [inicio, fim + 60] (cortada 1 min antes da proxima injecao) em que TAG49 (alarmes ativos) sobe com TAG48 != 4, ou TAG48 muda para
#     um codigo diferente de 0 e de 4 (04 = fim de memoria, nao e de processo); trip = bomba em Falha (TAG42/43 = 4);
#   - antecedencia = CLP - IA (minutos, com sinal; negativa = CLP primeiro);
#   - categoria por injecao: PRINCIPAL pela IA3 (mesma regra de deteccao do placar, >= 3 minutos seguidos);
#     a categoria pela IA1 (1 leitura) e secundaria e so relatada;
#   - alvo 0 (bomba principal no instante, W43) = TAG44 no ultimo minuto antes do inicio, como o placar; sem valor
#     1/2, ALVO vale para as duas bombas e OUTRA fica de fora; CANAL = canal de sensor (falhas 20-27, fora da lista).
import json, re, sys, urllib.request
from collections import defaultdict
from datetime import datetime, timedelta
import os

AQUI = os.path.dirname(os.path.abspath(__file__))
R = os.path.normpath(os.path.join(AQUI, "..", "..", ".."))
LOG, INI, FIM = sys.argv[1], datetime.fromisoformat(sys.argv[2]), datetime.fromisoformat(sys.argv[3])
BRIDGE = sys.argv[4] if len(sys.argv) > 4 else "http://localhost:5001"
M = timedelta(minutes=1)
ESCOLHIDAS = {3, 4, 5, 8, 9, 10}
BOMBA = {1: dict(corrente="TAG27", vibracao="TAG29", frequencia="TAG31", temperaturaEnrolamento="TAG34",
                 temperaturaMancal="TAG36", estado="TAG42"),
         2: dict(corrente="TAG28", vibracao="TAG30", frequencia="TAG32", temperaturaEnrolamento="TAG35",
                 temperaturaMancal="TAG37", estado="TAG43")}
SLOTS = [("A", "TAG61", "TAG62", "TAG63"), ("B", "TAG65", "TAG66", "TAG67"), ("C", "TAG69", "TAG70", "TAG71")]


MAPA_CAMPANHA = os.path.join(AQUI, "placar_mapa_0912.json")  # principal (03, 05 e 10 corrigidas pelo codigo do simulador)
MAPA_FERRAMENTA = os.path.join(R, "tools", "Cp300OfflineReplay", "placar_falhas_cp300.json")  # secundario, so relato


def placar(caminho):
    txt = "".join(l for l in open(caminho, encoding="utf-8") if not l.lstrip().startswith("//"))
    d = json.loads(txt)
    return ({int(k): v["tags"] for k, v in d["falhas"].items()},
            (d.get("canaisSensor", {}), d.get("efeitosPorCanal", {})), d.get("tagBombaPrincipal", "TAG44"))


def bridge(tag):
    url = (f"{BRIDGE}/historico?tagName=PK2.{tag}&inicio={(INI - timedelta(hours=1)):%Y-%m-%dT%H:%M:%S}"
           f"&fim={(FIM + timedelta(hours=1)):%Y-%m-%dT%H:%M:%S}")
    d = json.load(urllib.request.urlopen(url, timeout=120))
    return {datetime.fromisoformat(x["dataHora"][:19]): x["valor"] for x in d}


def leituras_ia():
    """(tag) -> {minuto da leitura: True/False (alarme)}; mesma leitura do log que o monitor_aovivo.py."""
    rx_ini = re.compile(r"Predi.{1,3}ao iniciada cliente PK2 tag PK2\.(TAG\d+)")
    rx_leit = re.compile(r"HISTORICO RECORTADO NA LEITURA Cliente=PK2 Tag=PK2\.(TAG\d+) Leitura=(\S+ \S+)")
    out = defaultdict(dict)
    tag = t = None
    for ln in open(LOG, encoding="utf-8", errors="replace"):
        s = ln.strip()
        m = rx_ini.search(s)
        if m:
            tag, t = m.group(1), None
            continue
        if tag is None:
            continue
        m = rx_leit.search(s)
        if m and m.group(1) == tag and t is None:
            t = datetime.strptime(m.group(2), "%Y-%m-%d %H:%M:%S")
            continue
        if s.startswith("Resumo:") and t is not None:
            out[tag][t] = "Foi detectada uma anomalia" in s
            tag = None
    return out


def tags_da_falha(cod, bomba, alvo, mapa, canais):
    """Mesma regra do placar (Cp300Placar.ResolverTags): bomba = 1/2 resolvida; None -> ALVO vale para as duas
    bombas e OUTRA fica de fora; CANAL = canal de sensor (alvo % 100) + efeitosPorCanal."""
    res = []
    for x in mapa.get(cod, []):
        if x.startswith(("ALVO.", "OUTRA.")):
            outra, campo = x.startswith("OUTRA."), x.split(".", 1)[1]
            if bomba is None:
                if not outra:
                    res += [BOMBA[b][campo] for b in (1, 2)]
            else:
                res.append(BOMBA[(2 if bomba == 1 else 1) if outra else bomba][campo])
        elif x == "CANAL":
            c = str(alvo % 100)
            if c in canais[0]:
                res.append(canais[0][c])
            res += canais[1].get(c, [])
        else:
            res.append(x)
    return sorted(set(res), key=lambda t: int(t[3:]) if t[3:].isdigit() else 999)


def main():
    mapa, canais, tag_principal = placar(MAPA_CAMPANHA)
    mapa_ferr = placar(MAPA_FERRAMENTA)[0]
    ia = leituras_ia()
    g = {t: bridge(t) for t in (tag_principal, "TAG61", "TAG62", "TAG63", "TAG65", "TAG66", "TAG67", "TAG69", "TAG70", "TAG71",
                                "TAG73", "TAG42", "TAG43", "TAG46", "TAG48", "TAG49")}
    print(f"Janela {INI:%d/%m %H:%M} -> {FIM:%H:%M}; log {os.path.basename(LOG)}; leituras da IA no log: "
          f"{sum(len(v) for v in ia.values())} em {len(ia)} tags")

    # injecoes pelo gabarito
    inj = []
    for nome, tc, ta, ts in SLOTS:
        atual = None
        for t in sorted(k for k in g[tc] if INI <= k <= FIM):
            cod = int(g[tc][t])
            if cod and (atual is None or atual["cod"] != cod or t - atual["fim"] > M):
                if atual:
                    inj.append(atual)
                atual = dict(slot=nome, cod=cod, ini=t, fim=t, alvo=int(g[ta].get(t, -1)), sev=0)
            if cod and atual:
                atual["fim"] = t
                atual["sev"] = max(atual["sev"], int(g[ts].get(t, 0)))
            if not cod and atual:
                inj.append(atual)
                atual = None
        if atual:
            inj.append(atual)
    inj.sort(key=lambda e: e["ini"])
    print(f"\nInjecoes no gabarito: {len(inj)}")

    linhas = []
    for i, e in enumerate(inj):
        cod, alvo = e["cod"], e["alvo"]
        # janela do CLP: [inicio, fim + 60], cortada 1 min antes do inicio da proxima injecao (qualquer slot)
        prox = [x["ini"] for x in inj[i + 1:] if x["ini"] > e["ini"]]
        clp_fim = min([e["fim"] + 60 * M] + [min(prox) - M] if prox else [e["fim"] + 60 * M])
        estados = {b: g[BOMBA[b]["estado"]].get(e["ini"]) for b in (1, 2)}
        if alvo in (1, 2):
            bomba = alvo
        elif alvo == 0:  # principal no instante (W43): ultimo valor antes do inicio, ou no inicio (como o placar)
            antes = [t for t in g[tag_principal] if t < e["ini"]]
            v = g[tag_principal][max(antes)] if antes else g[tag_principal].get(e["ini"])
            bomba = int(round(v)) if v is not None and round(v) in (1, 2) else None
        else:
            bomba = None
        tags = tags_da_falha(cod, bomba, alvo, mapa, canais)
        excl = [tg for tg in tags if any(v and e["ini"] - 20 * M <= t < e["ini"] for t, v in ia.get(tg, {}).items())]
        validas = [tg for tg in tags if tg not in excl]
        jan_fim = e["fim"] + 10 * M
        ia1 = min(((t, tg) for tg in validas for t, v in ia.get(tg, {}).items() if v and e["ini"] <= t <= jan_fim),
                  default=None)
        ia1_sem_p21 = min(((t, tg) for tg in tags for t, v in ia.get(tg, {}).items() if v and e["ini"] <= t <= jan_fim),
                          default=None)
        def ia3_de(lista):
            r = None
            for tg in lista:
                seq = sorted((t, v) for t, v in ia.get(tg, {}).items() if e["ini"] <= t <= jan_fim)
                n = 0
                for t, v in seq:
                    n = n + 1 if v else 0
                    if n == 3 and (r is None or t < r[0]):
                        r = (t, tg)
                        break
            return r
        ia3 = ia3_de(validas)
        tags_f = tags_da_falha(cod, bomba, alvo, mapa_ferr, canais)
        excl_f = [tg for tg in tags_f if any(v and e["ini"] - 20 * M <= t < e["ini"] for t, v in ia.get(tg, {}).items())]
        ia3_f = ia3_de([tg for tg in tags_f if tg not in excl_f])
        # CLP
        clp = None
        seqclp = []
        prev48, prev49 = g["TAG48"].get(e["ini"] - M), g["TAG49"].get(e["ini"] - M)
        for t in sorted(k for k in g["TAG48"] if e["ini"] <= k <= clp_fim):
            a48, a49 = g["TAG48"].get(t), g["TAG49"].get(t)
            if (a48, a49) != (prev48, prev49):
                seqclp.append(f"{t:%H:%M} TAG48={a48:g} TAG49={a49:g}")
                sobe = a49 is not None and prev49 is not None and a49 > prev49 and a48 != 4
                muda = a48 is not None and a48 != prev48 and a48 not in (0, 4)
                if clp is None and (sobe or muda):
                    clp = (t, int(a48))
            prev48, prev49 = a48, a49
        trip = min((t for b in ("TAG42", "TAG43") for t, v in g[b].items()
                    if v == 4 and e["ini"] <= t <= clp_fim), default=None)
        def categoria(ia_):
            if ia_ and clp:
                return "IA primeiro" if ia_[0] < clp[0] else ("mesmo minuto" if ia_[0] == clp[0] else "CLP primeiro")
            return "so IA" if ia_ else ("so CLP" if clp else "nenhum")
        cat, cat1, cat_f = categoria(ia3), categoria(ia1), categoria(ia3_f)
        ant = (lambda a: f"{(clp[0] - a[0]).total_seconds() / 60:+.0f}" if (a and clp) else "-")
        print(f"\n== {cod:02d} slot {e['slot']} alvo {alvo} | {e['ini']:%H:%M} -> {e['fim']:%H:%M} "
              f"({int((e['fim'] - e['ini']) / M) + 1} min, sev max {e['sev']})"
              + ("" if cod in ESCOLHIDAS else "  [FORA DA LISTA PRE-REGISTRADA]"))
        print(f"   estado no inicio: B-01 TAG42={estados[1]} B-02 TAG43={estados[2]} (2 = Operando); principal {tag_principal}={g[tag_principal].get(e['ini'])}; "
              f"bomba alvo: {bomba or ('as duas (nao resolvida)' if alvo == 0 else 'sensor/nenhuma')} | set-point TAG46={g['TAG46'].get(e['ini'])}")
        print(f"   tags da falha: {', '.join(tags) or '-'} | excluidas pela P21: {', '.join(excl) or 'nenhuma'}")
        print(f"   IA1: {f'{ia1[0]:%H:%M} {ia1[1]} (+{int((ia1[0] - e['ini']) / M)})' if ia1 else 'sem alarme'} | "
              f"IA3: {f'{ia3[0]:%H:%M} {ia3[1]} (+{int((ia3[0] - e['ini']) / M)})' if ia3 else 'nao'} | "
              f"IA1 sem a P21 (so relato): {f'{ia1_sem_p21[0]:%H:%M} {ia1_sem_p21[1]}' if ia1_sem_p21 else 'sem alarme'}")
        print(f"   CLP: {f'{clp[0]:%H:%M} codigo {clp[1]:02d} (+{int((clp[0] - e['ini']) / M)})' if clp else 'sem alarme'} | "
              f"trip: {f'{trip:%H:%M} (+{int((trip - e['ini']) / M)})' if trip else 'nao'} | janela do CLP ate {clp_fim:%H:%M}")
        print(f"   antecedencia CLP - IA1: {ant(ia1)} min | CLP - IA3: {ant(ia3)} min | CATEGORIA (IA3, principal): {cat} | pela IA1 (secundaria): {cat1}")
        print(f"   mapa da ferramenta (secundario, so relato): tags {', '.join(tags_f) or '-'} | P21: {', '.join(excl_f) or 'nenhuma'}"
              f" | IA3: {f'{ia3_f[0]:%H:%M} {ia3_f[1]}' if ia3_f else 'nao'} | CATEGORIA: {cat_f}")
        print(f"   sequencia do CLP: {'; '.join(seqclp) or 'sem mudanca'}")
        outras = sorted({tg for tg, d in ia.items() if tg not in tags
                         for t, v in d.items() if v and e["ini"] <= t <= jan_fim})
        print(f"   IA em tags fora da falha na janela: {', '.join(outras) or 'nenhuma'}")
        linhas.append((cod, cat, cat1, ant(ia1), ant(ia3)))

    print("\n== RESUMO (todas as injecoes, inclusive CLP primeiro e nenhum)")
    for cod, cat, cat1, a1, a3 in linhas:
        print(f"   {cod:02d}: IA3 {cat:13} CLP-IA3 {a3:>4} | IA1 {cat1:13} CLP-IA1 {a1:>4}")
    faltam = sorted(ESCOLHIDAS - {c for c, *_ in linhas})
    print(f"   pre-registradas sem injecao no gabarito: {', '.join(f'{c:02d}' for c in faltam) or 'nenhuma'}")

    # falsos fora das janelas (minutos-tag com alarme, pelo minuto da leitura)
    dentro = lambda t: any(e["ini"] - 20 * M <= t <= e["fim"] + 60 * M for e in inj)
    por_hora = defaultdict(int)
    for tg, d in ia.items():
        for t, v in d.items():
            if v and INI <= t < FIM and not dentro(t):
                por_hora[t.strftime("%H")] += 1
    print("\nAlarmes da IA fora das janelas [inicio - 20, fim + 60] (minutos-tag por hora): "
          + (", ".join(f"{h}h={n}" for h, n in sorted(por_hora.items())) or "nenhum"))


if __name__ == "__main__":
    main()
