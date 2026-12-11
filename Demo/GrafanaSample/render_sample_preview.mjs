import { readFileSync, writeFileSync } from 'node:fs';

const frame = JSON.parse(readFileSync(new URL('../../Assets/Data/GrafanaSamples/server_metrics_data.json', import.meta.url), 'utf8')).results.A.frames[0];
const fields = frame.schema.fields.map(field => field.name);
const columns = Object.fromEntries(fields.map((name, i) => [name, frame.data.values[i]]));
const nodes = ['node-01', 'node-02', 'node-03'];
const metrics = [
  ['CPU', 'cpu_percent', '#69b6ff', 0],
  ['MEMORY', 'memory_percent', '#7ed9b3', 1],
  ['TEMPERATURE', 'temperature_c', '#f4bd78', 2],
];
const escape = value => String(value).replaceAll('&', '&amp;').replaceAll('<', '&lt;');

let svg = `<svg xmlns="http://www.w3.org/2000/svg" width="1120" height="680" viewBox="0 0 1120 680">
<rect width="1120" height="680" fill="#101820"/>
<text x="40" y="48" fill="#dce9ef" font-family="Arial,sans-serif" font-size="25" font-weight="700">SERVER TELEMETRY / SAMPLE PREVIEW</text>
<text x="40" y="76" fill="#87a3b0" font-family="Arial,sans-serif" font-size="13">Synthetic saved readings • native Unity trend input • not a screenshot of Grafana</text>
<line x1="40" y1="98" x2="1080" y2="98" stroke="#2c414b"/>
`;

nodes.forEach((nodeId, row) => {
  const indices = columns.node_id.map((id, i) => id === nodeId ? i : -1).filter(i => i >= 0);
  const last = indices.at(-1);
  const x0 = 40 + row * 353;
  const status = columns.status[last];
  const statusColor = status === 'Critical' ? '#f06b6b' : status === 'Warning' ? '#f0bf62' : '#7ed9b3';
  svg += `<rect x="${x0}" y="124" width="333" height="476" rx="10" fill="#18252e" stroke="#314550"/>
    <text x="${x0 + 20}" y="160" fill="#dce9ef" font-family="Arial,sans-serif" font-size="22" font-weight="700">${nodeId}</text>
    <text x="${x0 + 20}" y="184" fill="#8ba6b2" font-family="Arial,sans-serif" font-size="13">${escape(columns.hostname[last])}</text>
    <rect x="${x0 + 225}" y="141" width="88" height="28" rx="14" fill="${statusColor}" fill-opacity="0.15"/>
    <text x="${x0 + 269}" y="160" fill="${statusColor}" font-family="Arial,sans-serif" font-size="12" text-anchor="middle">${status.toUpperCase()}</text>`;
  metrics.forEach(([label, field, color, lane]) => {
    const top = 222 + lane * 120;
    const value = columns[field][last];
    const points = indices.map((index, i) => {
      const x = x0 + 20 + i * 26.5;
      const y = top + 66 - Math.min(100, Math.max(0, columns[field][index] ?? 0)) * 0.5;
      return `${x.toFixed(1)},${y.toFixed(1)}`;
    }).join(' ');
    svg += `<text x="${x0 + 20}" y="${top}" fill="#8ba6b2" font-family="Arial,sans-serif" font-size="12">${label}</text>
      <text x="${x0 + 313}" y="${top}" fill="${color}" font-family="Arial,sans-serif" font-size="17" text-anchor="end">${value == null ? 'NO DATA' : `${value}${field === 'temperature_c' ? '°C' : '%'}`}</text>
      <line x1="${x0 + 20}" y1="${top + 68}" x2="${x0 + 313}" y2="${top + 68}" stroke="#30424c"/>`;
    if (value != null) svg += `<polyline fill="none" stroke="${color}" stroke-width="2.5" points="${points}"/>`;
  });
});

svg += `<line x1="40" y1="626" x2="1080" y2="626" stroke="#2c414b"/>
<text x="40" y="653" fill="#87a3b0" font-family="Arial,sans-serif" font-size="13">Saved frame → Unity quick charts    |    same node baselines → sample exporter → OTel Collector → Prometheus → Grafana demo</text>
</svg>`;
writeFileSync(new URL('./sample-data-preview.svg', import.meta.url), svg);
