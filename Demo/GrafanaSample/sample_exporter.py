"""Local demo exporter. Reads the same saved Grafana frame used by Unity."""

import json
import math
import time
from http.server import BaseHTTPRequestHandler, HTTPServer
from pathlib import Path


def load_nodes(path: Path):
    frame = json.loads(path.read_text(encoding="utf-8"))["results"]["A"]["frames"][0]
    columns = {
        field["name"]: values
        for field, values in zip(frame["schema"]["fields"], frame["data"]["values"])
    }
    latest = {}
    for row, node_id in enumerate(columns["node_id"]):
        if node_id not in latest or columns["time"][row] >= columns["time"][latest[node_id]]:
            latest[node_id] = row
    return [
        {name: values[row] for name, values in columns.items()}
        for _, row in sorted(latest.items())
    ]


NODES = load_nodes(Path("/demo/sample.json"))
METRICS = {
    "cpu_percent": "arimms_cpu_usage_percent",
    "memory_percent": "arimms_memory_usage_percent",
    "temperature_c": "arimms_temperature_celsius",
}


class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        if self.path != "/metrics":
            self.send_error(404)
            return
        lines = [f"# TYPE {name} gauge" for name in (*METRICS.values(), "arimms_node_up")]
        for index, node in enumerate(NODES):
            labels = f'{{node_id="{node["node_id"]}",hostname="{node["hostname"]}"}}'
            online = node["node_id"] != "node-06"  # Exercise the missing/offline case.
            lines.append(f"arimms_node_up{labels} {int(online)}")
            if not online:
                continue
            for field, metric in METRICS.items():
                value = node[field]
                if value is None:
                    continue
                variation = math.sin(time.monotonic() / 25 + index) * (2 if field != "temperature_c" else 1)
                lines.append(f"{metric}{labels} {max(0, min(100, value + variation)):.2f}")
        body = ("\n".join(lines) + "\n").encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", "text/plain; version=0.0.4; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)


if __name__ == "__main__":
    HTTPServer(("0.0.0.0", 8000), Handler).serve_forever()
