export type Cell = string | number | null;
export interface Dataset {
  columns: string[];
  rows: Cell[][];
}
export interface Overview {
  monthly: Dataset;
  totals: Dataset;
  cities: Dataset;
  recent: Dataset;
}
export interface Workspace {
  id: string;
  name: string;
}
export interface Asset {
  id: string;
  title: string;
  body: string;
  createdAt: string;
}
import { readEvents } from "./stream";
let token = "";
export async function agentStream(
  path: string,
  body: unknown,
  receive: (kind: string, data: Record<string, unknown>) => void,
) {
  const r = await fetch(
    (import.meta.env.VITE_API_ORIGIN ?? "") + "/api/v1" + path,
    {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Authorization: "Bearer " + token,
      },
      body: JSON.stringify(body),
      signal: AbortSignal.timeout(120000),
    },
  );
  if (!r.ok || !r.body) throw Error("request_failed");
  await readEvents(r.body, receive);
}
export function setToken(value: string) {
  token = value;
}
export async function api<T>(route: string, body?: unknown): Promise<T> {
  const response = await fetch(
    (import.meta.env.VITE_API_ORIGIN ?? "") + "/api/v1" + route,
    {
      method: body === undefined ? "GET" : "POST",
      headers: {
        ...(token ? { Authorization: "Bearer " + token } : {}),
        ...(body === undefined ? {} : { "Content-Type": "application/json" }),
      },
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: AbortSignal.timeout(65000),
    },
  );
  const text = await response.text();
  if (!response.ok) {
    let code = "request_failed";
    try {
      const problem = JSON.parse(text);
      code =
        problem.code ??
        Object.values(problem.errors ?? {})
          .flat()
          .join(" ") ??
        code;
    } catch {}
    throw Error(code || "HTTP " + response.status);
  }
  return JSON.parse(text || "null");
}
export function csv(data: Dataset) {
  const escape = (cell: Cell) => {
    let s = String(cell ?? "");
    if (typeof cell === "string" && /^[=+@\-\t\r]/.test(s)) s = "'" + s;
    return '"' + s.replaceAll('"', '""') + '"';
  };
  return [data.columns, ...data.rows]
    .map((r) => r.map(escape).join(","))
    .join("\r\n");
}
