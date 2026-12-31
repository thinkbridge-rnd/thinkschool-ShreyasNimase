import { randomUUID } from 'node:crypto';
import { existsSync } from 'node:fs';
import { DatabaseSync } from 'node:sqlite';
import { fileURLToPath } from 'node:url';

const target = 10_000;
const path = fileURLToPath(new URL('../../src/QuotesApi/loadtest.db', import.meta.url));

if (!existsSync(path)) {
  console.error('loadtest.db not found. Start the API against it once so the migrations create it.');
  process.exit(1);
}

const db = new DatabaseSync(path);
const now = new Date().toISOString().replace('T', ' ').replace('Z', '');

// EF Core stores Guids in SQLite as uppercase text.
let owner = db.prepare('SELECT Id FROM Users LIMIT 1').get()?.Id;
if (!owner) {
  owner = randomUUID().toUpperCase();
  db.prepare('INSERT INTO Users (Id, EntraObjectId, DisplayName, IsActive, CreatedAt) VALUES (?, ?, ?, 1, ?)')
    .run(owner, randomUUID().toUpperCase(), 'Load test', `${now}+00:00`);
}

const existing = db.prepare('SELECT COUNT(*) AS n FROM Quotes').get().n;
const insert = db.prepare(
  'INSERT INTO Quotes (Author, Text, CreatedAtUtc, IsDeleted, OwnerId) VALUES (?, ?, ?, 0, ?)');

db.exec('BEGIN');
for (let i = existing + 1; i <= target; i++) {
  insert.run(`Author ${i % 100}`, `Load test quote ${i}`, now, owner);
}
db.exec('COMMIT');

console.log(`Quotes in loadtest.db: ${Math.max(existing, target)}`);
