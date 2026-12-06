import { Component, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import {
  ApiDiff,
  ColumnMapping, MOCK_MAPPINGS, MappingStatus, SOURCE_SCHEMA, TARGET_SCHEMA,
} from './mapping.model';

type Filter = 'all' | MappingStatus;
type Level = 'high' | 'mid' | 'low';
type Tab = 'explain' | 'sql' | 'diff';
type Side = 'src' | 'tgt';

@Component({ selector: 'app-root', templateUrl: './app.html', styleUrl: './app.scss' })
export class App {
  sourceTables = SOURCE_SCHEMA;
  targetTables = TARGET_SCHEMA;
  private http = inject(HttpClient);
  private apiUrl = 'http://localhost:5080';

  apiStatus = signal<'loading' | 'ok' | 'error'>('loading');
  apiDiffs = signal<ApiDiff[]>([]);
  apiScript = signal('');

  kindLabels: Record<string, string> = {
    TableMissingInTarget: 'Table absente de la cible',
    TableMissingInSource: 'Table uniquement dans la cible',
    ColumnMissingInTarget: 'Colonne absente de la cible',
    ColumnMissingInSource: 'Colonne uniquement dans la cible',
    TypeDifferent: 'Type différent',
    LengthDifferent: 'Longueur différente',
    NullabilityDifferent: 'Nullabilité différente',
  };

  constructor() { this.loadApi(); }

  loadApi() {
    this.apiStatus.set('loading');
    this.http.get<ApiDiff[]>(`${this.apiUrl}/api/demo/diff`).subscribe({
      next: d => { this.apiDiffs.set(d); this.apiStatus.set('ok'); },
      error: () => this.apiStatus.set('error'),
    });
    this.http.get(`${this.apiUrl}/api/demo/script`, { responseType: 'text' }).subscribe({
      next: s => this.apiScript.set(s),
      error: () => this.apiScript.set(''),
    });
  }
  mappings = signal<ColumnMapping[]>(MOCK_MAPPINGS);
  filter = signal<Filter>('all');
  search = signal('');
  selectedId = signal<number>(MOCK_MAPPINGS[0].id);
  tab = signal<Tab>('explain');
  copied = signal(false);
  open = signal<Record<string, boolean>>({ 'src:Customers': true, 'src:Orders': true, 'tgt:customers': true, 'tgt:orders': true });

  nav = [
    { icon: '▦', label: 'Projets', active: false },
    { icon: '⚡', label: 'Connexions', active: false },
    { icon: '☰', label: 'Schémas', active: false },
    { icon: '⇄', label: 'Revue des mappings', active: true },
    { icon: '✦', label: 'Explications IA', active: false },
    { icon: '</>', label: 'Scripts & export', active: false },
  ];
  steps = ['Connexion', 'Extraction', 'Canonique', 'Diff', 'Matching ML', 'Génération SQL', 'Explications', 'Revue & export'];
  currentStep = 7;

  filters: { key: Filter; label: string }[] = [
    { key: 'all', label: 'Tous' }, { key: 'pending', label: 'À décider' },
    { key: 'accepted', label: 'Validés' }, { key: 'rejected', label: 'Rejetés' },
  ];
  tabs: { key: Tab; label: string }[] = [
    { key: 'explain', label: 'Explication IA' }, { key: 'sql', label: 'Script SQL' }, { key: 'diff', label: 'Diff' },
  ];

  visible = computed(() => {
    const f = this.filter(), q = this.search().trim().toLowerCase();
    return [...this.mappings()]
      .sort((a, b) => b.score - a.score)
      .filter(m => f === 'all' || m.status === f)
      .filter(m => !q || `${m.srcTable}.${m.srcCol} ${m.tgtTable}.${m.tgtCol}`.toLowerCase().includes(q));
  });

  selected = computed(() => this.mappings().find(m => m.id === this.selectedId()));

  stats = computed(() => {
    const list = this.mappings(), n = list.length || 1;
    const count = (l: Level) => list.filter(m => this.level(m.score) === l).length;
    const high = count('high'), mid = count('mid'), low = count('low');
    const decided = list.filter(m => m.status !== 'pending').length;
    const a = Math.round((high / n) * 100), b = a + Math.round((mid / n) * 100);
    return {
      total: list.length, high, mid, low, decided,
      accepted: list.filter(m => m.status === 'accepted').length,
      progress: Math.round((decided / n) * 100),
      donut: `conic-gradient(#16a34a 0 ${a}%, #f59e0b ${a}% ${b}%, #ef4444 ${b}% 100%)`,
    };
  });

  risks = computed(() =>
    this.mappings()
      .filter(m => m.status !== 'rejected')
      .flatMap(m => m.diffs.map(d => ({
        id: m.id, where: `${m.srcTable}.${m.srcCol}`, kind: d.kind, detail: d.detail,
        sev: d.kind === 'ColumnMissingInTarget' ? 'info' : 'warn',
      }))));

  level(s: number): Level { return s >= 0.85 ? 'high' : s >= 0.5 ? 'mid' : 'low'; }
  levelLabel(s: number) { return { high: 'Auto-proposé', mid: 'À revoir', low: 'Non mappé' }[this.level(s)]; }
  nullText(n: boolean | null) { return n === null ? '—' : n ? 'NULL' : 'NOT NULL'; }

  setStatus(id: number, status: MappingStatus) {
    this.mappings.update(l => l.map(m => (m.id === id ? { ...m, status } : m)));
  }
  acceptAllHigh() {
    this.mappings.update(l => l.map(m => (m.status === 'pending' && m.score >= 0.85 ? { ...m, status: 'accepted' } : m)));
  }
  select(id: number) {
    this.selectedId.set(id);
    const m = this.mappings().find(x => x.id === id);
    if (m) this.open.update(o => ({ ...o, ['src:' + m.srcTable]: true, ...(m.tgtTable ? { ['tgt:' + m.tgtTable]: true } : {}) }));
  }
  toggle(key: string) { this.open.update(o => ({ ...o, [key]: !o[key] })); }

  colState(side: Side, table: string, col: string): 'accepted' | 'pending' | 'none' {
    const m = this.mappings().find(x => side === 'src'
      ? x.srcTable === table && x.srcCol === col : x.tgtTable === table && x.tgtCol === col);
    return !m || m.status === 'rejected' ? 'none' : m.status === 'accepted' ? 'accepted' : 'pending';
  }
  isSelectedCol(side: Side, table: string, col: string): boolean {
    const m = this.selected();
    return !!m && (side === 'src' ? m.srcTable === table && m.srcCol === col : m.tgtTable === table && m.tgtCol === col);
  }

  async copySql(sql: string) {
    try { await navigator.clipboard.writeText(sql); this.copied.set(true); setTimeout(() => this.copied.set(false), 1500); } catch {}
  }
  exportSql() {
    const body = this.mappings().filter(m => m.status === 'accepted' && m.sql)
      .map(m => `-- ${m.srcTable}.${m.srcCol}\n${m.sql}`).join('\n\n');
    const text = '-- Script généré par SchemaShift (PostgreSQL). À relire avant exécution.\n\n' + body + '\n';
    const a = document.createElement('a');
    a.href = URL.createObjectURL(new Blob([text], { type: 'text/plain;charset=utf-8' }));
    a.download = 'schemashift-migration.sql';
    a.click();
    URL.revokeObjectURL(a.href);
  }
}