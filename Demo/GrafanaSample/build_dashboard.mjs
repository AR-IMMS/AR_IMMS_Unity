import { writeFileSync } from 'node:fs';

const dataSource = { type: 'prometheus', uid: 'arimms-sample-prometheus' };
const nodeIds = Array.from({ length: 8 }, (_, i) => `node-${String(i + 1).padStart(2, '0')}`);
const metrics = [
  ['CPU usage', 'arimms_cpu_usage_percent', 'percent', 85, 95],
  ['Memory usage', 'arimms_memory_usage_percent', 'percent', 85, 95],
  ['Temperature', 'arimms_temperature_celsius', 'celsius', 70, 80],
];

const target = (metric, instant) => ({
  datasource: dataSource,
  expr: `${metric}{node_id="\${node_id}"}`,
  refId: 'A', legendFormat: '{{hostname}}', instant, range: !instant,
});
const fieldConfig = (unit, warning, critical) => ({
  defaults: {
    unit, noValue: 'NO DATA', min: 0,
    thresholds: { mode: 'absolute', steps: [
      { color: 'green', value: null },
      { color: 'orange', value: warning },
      { color: 'red', value: critical },
    ] },
  },
  overrides: [],
});
const stat = (id, title, metric, unit, warning, critical, x) => ({
  id, title, type: 'stat', datasource: dataSource,
  gridPos: { x, y: 0, w: 6, h: 5 },
  targets: [target(metric, true)],
  fieldConfig: fieldConfig(unit, warning, critical),
  options: {
    reduceOptions: { calcs: ['lastNotNull'], fields: '', values: false },
    colorMode: 'background', graphMode: 'area', textMode: 'auto',
  },
});
const trend = (id, title, metric, unit, warning, critical, x) => {
  const config = fieldConfig(unit, warning, critical);
  config.defaults.custom = {
    drawStyle: 'line', lineWidth: 2, fillOpacity: 12,
    showPoints: 'never', spanNulls: false,
  };
  return {
    id, title: `${title} / history`, type: 'timeseries', datasource: dataSource,
    gridPos: { x, y: 5, w: 8, h: 9 },
    targets: [target(metric, false)], fieldConfig: config,
    options: {
      legend: { displayMode: 'list', placement: 'bottom', showLegend: true },
      tooltip: { mode: 'single', sort: 'none' },
    },
  };
};

const panels = [stat(1, 'Node online', 'arimms_node_up', 'none', 0, 1, 0)];
panels[0].fieldConfig.defaults.thresholds.steps = [
  { color: 'red', value: null }, { color: 'green', value: 1 },
];
metrics.forEach(([title, metric, unit, warning, critical], index) => {
  panels.push(stat(index + 2, title, metric, unit, warning, critical, (index + 1) * 6));
  panels.push(trend(index + 5, title, metric, unit, warning, critical, index * 8));
});

const dashboard = {
  uid: 'arimms-sample-nodes',
  title: 'SAMPLE / AR-IMMS server telemetry',
  description: 'Synthetic readings for the student XR demo. No production nodes are connected.',
  schemaVersion: 41, version: 1, editable: false,
  tags: ['sample', 'ar-imms'], timezone: 'browser',
  time: { from: 'now-15m', to: 'now' }, refresh: '10s',
  annotations: { list: [] },
  templating: { list: [{
    name: 'node_id', label: 'Demo node', type: 'custom',
    query: nodeIds.join(','),
    current: { text: nodeIds[0], value: nodeIds[0] },
    options: nodeIds.map(node => ({ text: node, value: node, selected: node === nodeIds[0] })),
    includeAll: false, multi: false,
  }] },
  panels,
};

writeFileSync(new URL('./server-node-sample-dashboard.json', import.meta.url),
  JSON.stringify(dashboard, null, 2) + '\n');
