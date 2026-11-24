# Run from NorthBank/: python graphify-out/build.py
# Code is re-read every run. Notes come from notes.json (see build_notes.py).
import json
from pathlib import Path
from graphify.detect import detect
from graphify.extract import extract
from graphify.build import build_from_json
from graphify.cluster import cluster, score_all
from graphify.analyze import god_nodes, surprising_connections, suggest_questions
from graphify.report import generate
from graphify.export import to_json, to_html

if __name__ == '__main__':
    root = Path('.').resolve()
    out = root / 'graphify-out'
    d = detect(root)
    code = [Path(f) for f in d['files']['code'] if out not in Path(f).resolve().parents]
    r = extract(code, cache_root=root, root=root)
    notes = json.loads((out / 'notes.json').read_text(encoding='utf-8'))
    ids = {n['id'] for n in r['nodes']} | {n['id'] for n in notes['nodes']}
    missing = {e[k] for e in notes['edges'] for k in ('source', 'target')} - ids
    if missing:
        print('WARNING: notes point at code that no longer exists:', *sorted(missing), sep='\n  ')
    for item in notes['nodes'] + notes['edges']:
        item['_origin'] = 'semantic'
    r['nodes'] += notes['nodes']
    r['edges'] += notes['edges']
    r['hyperedges'] = r.get('hyperedges', []) + notes['hyperedges']
    G = build_from_json(r, root=str(root), directed=False)
    c = cluster(G)
    # name each community after its most connected node
    labels = {i: G.nodes[max(m, key=G.degree)].get('label', str(i)) for i, m in c.items()}
    if not to_json(G, c, str(out / 'graph.json'), community_labels=labels):
        raise SystemExit('graph.json not written: new graph is smaller than the existing one')
    report = generate(G, c, score_all(G, c), labels, god_nodes(G), surprising_connections(G, c), d,
                      {'input': 0, 'output': 0}, str(root), suggested_questions=suggest_questions(G, c, labels))
    (out / 'GRAPH_REPORT.md').write_text(report, encoding='utf-8')
    to_html(G, c, str(out / 'graph.html'), community_labels=labels)
    print(G.number_of_nodes(), 'nodes', G.number_of_edges(), 'edges', len(c), 'communities')
