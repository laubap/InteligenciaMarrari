# Uso: python -I d3c_ler_copia.py ler <copia.db> <pasta> [--q3]
#      python -I d3c_ler_copia.py comparar <resumo_a.json> <resumo_b.json>
import sqlite3, sys, json, hashlib, pathlib

def ler(db, out, q3):
    out = pathlib.Path(out); out.mkdir(parents=True, exist_ok=True)
    con = sqlite3.connect(pathlib.Path(db).resolve().as_uri() + '?mode=ro', uri=True)
    q = lambda s: con.execute(s).fetchall()
    r = {'arquivo': str(pathlib.Path(db).resolve()),
         'integrity_check': q('PRAGMA integrity_check')[0][0],
         'journal_mode': q('PRAGMA journal_mode')[0][0],
         'migrations': [m for (m,) in q('SELECT MigrationId FROM "__EFMigrationsHistory" ORDER BY MigrationId')],
         'schema': [list(x) for x in q("SELECT type,name,tbl_name,sql FROM sqlite_master WHERE name NOT LIKE 'sqlite_%' ORDER BY type,name")],
         'perfis_por_cliente': [list(x) for x in q('SELECT ClienteId, COUNT(*) FROM PerfisIa GROUP BY ClienteId ORDER BY ClienteId')],
         'tabelas': {}}
    for (t,) in q("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name"):
        h, n = hashlib.sha256(), 0
        for row in con.execute(f'SELECT * FROM "{t}" ORDER BY rowid'):
            h.update(repr(row).encode('utf-8')); n += 1
        r['tabelas'][t] = {'linhas': n, 'sha256': h.hexdigest()}
    (out / 'resumo.json').write_text(json.dumps(r, ensure_ascii=False, indent=1), encoding='utf-8')
    print('integrity_check =', r['integrity_check'], '| journal_mode =', r['journal_mode'])
    print('migrations =', len(r['migrations']), '| ultima =', r['migrations'][-1])
    print('PerfisVersoesIa existe =', 'PerfisVersoesIa' in r['tabelas'])
    print('perfis por cliente =', r['perfis_por_cliente'])
    for t, v in r['tabelas'].items(): print(f'  {t}: {v["linhas"]}')
    if q3:
        cur = con.execute("SELECT * FROM PerfisIa WHERE ClienteId = 'PK2' ORDER BY Id")
        cols = [d[0] for d in cur.description]
        linhas = [dict(zip(cols, row)) for row in cur]
        p = out / 'q3_PerfisIa_PK2.json'
        p.write_text(json.dumps({'origem': r['arquivo'], 'tabela': 'PerfisIa', 'clienteId': 'PK2',
                                 'colunas': cols, 'linhas': linhas}, ensure_ascii=False, indent=1), encoding='utf-8')
        print('Q3:', len(linhas), 'linhas,', len(cols), 'colunas, sha256 =', hashlib.sha256(p.read_bytes()).hexdigest().upper())
    con.close()

def comparar(a, b):
    A = json.load(open(a, encoding='utf-8')); B = json.load(open(b, encoding='utf-8'))
    for t in sorted(set(A['tabelas']) | set(B['tabelas'])):
        x, y = A['tabelas'].get(t), B['tabelas'].get(t)
        print(f"{'IGUAL    ' if x == y else 'DIFERENTE'} {t}: {x and x['linhas']} -> {y and y['linhas']}")
    sa = {tuple(s) for s in A['schema']}; sb = {tuple(s) for s in B['schema']}
    for s in sorted(sa - sb): print('SCHEMA SAIU  :', s[0], s[1])
    for s in sorted(sb - sa): print('SCHEMA ENTROU:', s[0], s[1])
    print('migrations:', len(A['migrations']), '->', len(B['migrations']),
          '| novas:', [m for m in B['migrations'] if m not in A['migrations']])

if __name__ == '__main__':
    if sys.argv[1] == 'ler': ler(sys.argv[2], sys.argv[3], '--q3' in sys.argv)
    elif sys.argv[1] == 'comparar': comparar(sys.argv[2], sys.argv[3])
