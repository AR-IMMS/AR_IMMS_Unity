import { readFileSync, writeFileSync } from 'node:fs';

const source = new URL('../../Assets/Data/GrafanaSamples/server_metrics_data.json', import.meta.url);
const document = JSON.parse(readFileSync(source, 'utf8'));
const frame = document.results.A.frames[0];
const fields = frame.schema.fields.map(field => field.name);
const columns = Object.fromEntries(fields.map((name, i) => [name, frame.data.values[i]]));
const latest = new Map();
columns.node_id.forEach((nodeId, row) => {
  if (!latest.has(nodeId) || columns.time[row] >= columns.time[latest.get(nodeId)]) latest.set(nodeId, row);
});

const rows = [];
for (const [nodeId, row] of [...latest.entries()].sort()) {
  const index = Number(nodeId.slice(-2)) - 1;
  for (let step = 0; step < 12; step++) {
    const change = Math.sin((step - 11) * 0.55 + index * 0.7) - Math.sin(index * 0.7);
    const value = (name, scale) => columns[name][row] == null
      ? null : Math.max(0, Math.min(100, +(columns[name][row] + change * scale).toFixed(1)));
    rows.push({
      time: columns.time[row] - (11 - step) * 30_000,
      node_id: nodeId,
      hostname: columns.hostname[row],
      cpu_percent: value('cpu_percent', 3),
      memory_percent: value('memory_percent', 2),
      temperature_c: value('temperature_c', 1.5),
      status: columns.status[row],
    });
  }
}
frame.data.values = fields.map(name => rows.map(row => row[name]));
writeFileSync(source, JSON.stringify(document, null, 2) + '\n');
