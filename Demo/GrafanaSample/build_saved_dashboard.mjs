import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const output = resolve(process.argv[2]);
const dashboard = JSON.parse(readFileSync(new URL('./server-node-sample-dashboard.json', import.meta.url)));
const source = JSON.parse(readFileSync(new URL('../../Assets/Data/GrafanaSamples/server_metrics_data.json', import.meta.url)));
const frame = source.results.A.frames[0];
const columns = Object.fromEntries(frame.schema.fields.map((field, index) => [field.name, frame.data.values[index]]));
const nodes = [...new Set(columns.node_id)].sort();
const times = [...new Set(columns.time)].sort((left, right) => left - right);
// Match the Unity sample adapter's missing and five-minute stale labels.
columns.status = columns.status.map((status, index) => {
  if ([columns.cpu_percent, columns.memory_percent, columns.temperature_c].some(metric => metric[index] == null)) {
    return 'Missing';
  }
  return times.at(-1) - columns.time[index] > 300000 ? 'Stale' : status;
});
const datasource = { type: 'grafana-testdata-datasource', uid: 'arimms-saved-testdata' };
const metrics = { 1: 'status', 2: 'cpu_percent', 3: 'memory_percent', 4: 'temperature_c', 5: 'cpu_percent', 6: 'memory_percent', 7: 'temperature_c' };

for (const panel of dashboard.panels) {
  const samples = new Map();
  for (const [index, node] of columns.node_id.entries()) {
    samples.set(`${columns.time[index]}:${node}`, columns[metrics[panel.id]][index]);
  }
  const csv = [
    ['Time', ...nodes].join(','),
    ...times.map(time => [
      new Date(time).toISOString(),
      ...nodes.map(node => samples.get(`${time}:${node}`) ?? ''),
    ].join(',')),
  ].join('\n');
  panel.datasource = datasource;
  panel.targets = [{ refId: 'A', datasource, scenarioId: 'csv_content', csvContent: csv }];
  panel.transformations = [{
    id: 'filterFieldsByName',
    options: { include: { pattern: '^(Time|${node_id})$' } },
  }];
  if (panel.type === 'stat') {
    panel.options.reduceOptions = { calcs: ['lastNotNull'], values: false, fields: '/^node-/' };
  }
  if (panel.id === 1) {
    panel.title = 'Node status';
    panel.fieldConfig.defaults.mappings = [{
      type: 'value',
      options: {
        Healthy: { color: 'green', text: 'Healthy' },
        Warning: { color: 'orange', text: 'Warning' },
        Critical: { color: 'red', text: 'Critical' },
        Stale: { color: 'gray', text: 'Stale' },
        Missing: { color: 'gray', text: 'Missing' },
      },
    }];
  }
}

Object.assign(dashboard, {
  uid: 'arimms-saved-nodes',
  title: 'AR-IMMS saved node samples',
  description: 'The saved CPU, memory, temperature, and status samples used by the Unity dashboard.',
  editable: false,
  refresh: '',
  time: { from: new Date(times[0] - 30000).toISOString(), to: new Date(times.at(-1) + 30000).toISOString() },
  templating: { list: [{
    name: 'node_id',
    label: 'Node',
    type: 'custom',
    query: nodes.join(','),
    current: { text: nodes[0], value: nodes[0], selected: true },
    options: nodes.map(node => ({ value: node, text: node, selected: node === nodes[0] })),
  }] },
});

const dashboards = join(output, 'dashboards');
const provisioning = join(output, 'provisioning');
for (const dir of [dashboards, join(provisioning, 'dashboards'), join(provisioning, 'datasources')]) {
  mkdirSync(dir, { recursive: true });
}
writeFileSync(join(dashboards, 'saved-nodes.json'), JSON.stringify(dashboard, null, 2));
writeFileSync(join(provisioning, 'dashboards', 'saved.yaml'),
  `apiVersion: 1\nproviders:\n  - name: Saved node samples\n    type: file\n    options:\n      path: ${JSON.stringify(dashboards)}\n`);
writeFileSync(join(provisioning, 'datasources', 'saved.yaml'),
  `apiVersion: 1\ndatasources:\n  - name: Saved Unity samples\n    uid: ${datasource.uid}\n    type: ${datasource.type}\n    isDefault: true\n`);
