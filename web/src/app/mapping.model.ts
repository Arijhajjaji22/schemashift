
export type MappingStatus = 'pending' | 'accepted' | 'rejected';

export interface DiffItem { kind: string; detail: string; }

export interface ColumnMapping {
  id: number;
  srcTable: string; srcCol: string; srcType: string; srcNullable: boolean;
  tgtTable: string | null; tgtCol: string | null; tgtType: string | null; tgtNullable: boolean | null;
  score: number; // entre 0 et 1
  status: MappingStatus;
  diffs: DiffItem[];
  explanation: string;
  sql: string | null;
}

export interface SchemaColumn { name: string; type: string; pk?: boolean; }
export interface SchemaTable { name: string; columns: SchemaColumn[]; }

export const SOURCE_SCHEMA: SchemaTable[] = [
  { name: 'Customers', columns: [
    { name: 'CustID', type: 'INT', pk: true },
    { name: 'CustName', type: 'NVARCHAR(100)' },
    { name: 'Email', type: 'NVARCHAR(150)' },
    { name: 'Notes', type: 'NVARCHAR(MAX)' },
  ]},
  { name: 'Orders', columns: [
    { name: 'OrderID', type: 'INT', pk: true },
    { name: 'Qty', type: 'INT' },
    { name: 'Flag', type: 'BIT' },
  ]},
  { name: 'Items', columns: [
    { name: 'ItemID', type: 'INT', pk: true },
    { name: 'Label', type: 'NVARCHAR(80)' },
  ]},
];

export const TARGET_SCHEMA: SchemaTable[] = [
  { name: 'customers', columns: [
    { name: 'customer_id', type: 'integer', pk: true },
    { name: 'full_name', type: 'varchar(80)' },
    { name: 'email', type: 'varchar(150)' },
  ]},
  { name: 'orders', columns: [
    { name: 'order_id', type: 'integer', pk: true },
    { name: 'quantity', type: 'integer' },
    { name: 'is_active', type: 'boolean' },
  ]},
  { name: 'items', columns: [
    { name: 'item_id', type: 'integer', pk: true },
    { name: 'label', type: 'varchar(80)' },
  ]},
];

export const MOCK_MAPPINGS: ColumnMapping[] = [
  {
    id: 1, srcTable: 'Customers', srcCol: 'Email', srcType: 'NVARCHAR(150)', srcNullable: false,
    tgtTable: 'customers', tgtCol: 'email', tgtType: 'varchar(150)', tgtNullable: false,
    score: 0.99, status: 'pending', diffs: [],
    explanation: 'Même nom, même type canonique (String) et même longueur. Aucune action nécessaire.',
    sql: null,
  },
  {
    id: 2, srcTable: 'Orders', srcCol: 'Qty', srcType: 'INT', srcNullable: false,
    tgtTable: 'orders', tgtCol: 'quantity', tgtType: 'integer', tgtNullable: true,
    score: 0.97, status: 'pending',
    diffs: [{ kind: 'NullabilityDifferent', detail: 'Nullable : False (source) contre True (cible).' }],
    explanation: 'La colonne Qty correspond à quantity avec 97 % de confiance. La cible accepte les NULL : ajoutez une contrainte NOT NULL si nécessaire.',
    sql: '-- ATTENTION : échouera s\'il existe déjà des valeurs NULL.\nALTER TABLE "public"."orders" ALTER COLUMN "quantity" SET NOT NULL;',
  },
  {
    id: 3, srcTable: 'Customers', srcCol: 'CustID', srcType: 'INT', srcNullable: false,
    tgtTable: 'customers', tgtCol: 'customer_id', tgtType: 'integer', tgtNullable: false,
    score: 0.95, status: 'pending', diffs: [],
    explanation: 'Les deux colonnes sont des clés primaires de type entier. Le nom CustID correspond à customer_id après normalisation (Cust → customer).',
    sql: null,
  },
  {
    id: 4, srcTable: 'Customers', srcCol: 'CustName', srcType: 'NVARCHAR(100)', srcNullable: false,
    tgtTable: 'customers', tgtCol: 'full_name', tgtType: 'varchar(80)', tgtNullable: false,
    score: 0.78, status: 'pending',
    diffs: [{ kind: 'LengthDifferent', detail: 'Longueur 100 (source) contre 80 (cible).' }],
    explanation: 'Correspondance probable (78 %) : même type String, noms sémantiquement proches. La cible est plus courte (80 contre 100) : les noms longs seraient tronqués lors de la migration des données. Il est conseillé d\'élargir la colonne cible.',
    sql: 'ALTER TABLE "public"."customers" ALTER COLUMN "full_name" TYPE VARCHAR(100);',
  },
  {
    id: 5, srcTable: 'Orders', srcCol: 'Flag', srcType: 'BIT', srcNullable: false,
    tgtTable: 'orders', tgtCol: 'is_active', tgtType: 'boolean', tgtNullable: false,
    score: 0.58, status: 'pending', diffs: [],
    explanation: 'Les types sont compatibles (BIT et boolean valent Boolean), mais les noms sont peu proches : confiance de 58 %. Vérifiez que Flag représente bien l\'état « actif » avant de valider.',
    sql: null,
  },
  {
    id: 6, srcTable: 'Customers', srcCol: 'Notes', srcType: 'NVARCHAR(MAX)', srcNullable: true,
    tgtTable: null, tgtCol: null, tgtType: null, tgtNullable: null,
    score: 0.31, status: 'pending',
    diffs: [{ kind: 'ColumnMissingInTarget', detail: 'La colonne Customers.Notes n\'existe pas dans la cible.' }],
    explanation: 'Aucune colonne cible ne ressemble assez à Notes (meilleur score : 31 %). Elle peut être créée dans la cible ou ignorée.',
    sql: 'ALTER TABLE "public"."customers" ADD COLUMN "Notes" TEXT;',
  },
  {
    id: 7, srcTable: 'Orders', srcCol: 'OrderID', srcType: 'INT IDENTITY', srcNullable: false,
    tgtTable: 'orders', tgtCol: 'order_id', tgtType: 'integer', tgtNullable: false,
    score: 0.96, status: 'pending', diffs: [],
    explanation: 'Clé primaire à clé primaire, même type entier. OrderID devient order_id (PascalCase vers snake_case).',
    sql: null,
  },

];
export interface ApiDiff {
  kind: string;
  table: string;
  column: string | null;
  detail: string;
}