export type Cell = string | number | null;
export interface Dataset {
  columns: string[];
  rows: Cell[][];
  truncated?: boolean;
  affectedRows?: number | null;
}
// Carries the server's error body, for example the approval a data-changing query needs.
export class ApiError extends Error {
  readonly problem: Record<string, unknown>;
  constructor(code: string, problem: Record<string, unknown>) {
    super(code);
    this.problem = problem;
  }
}
export interface Overview {
  monthly: Dataset;
  totals: Dataset;
  cities: Dataset;
  recent: Dataset;
}
export interface DatabaseInfo {
  name: string;
  host: string;
  port: number;
  database: string;
  schema: string;
}
// A workspace either has a connected database or uses the synthetic demo.
export interface Workspace {
  id: string;
  name: string;
  database?: DatabaseInfo | null;
}
export interface DatabaseSummary {
  demo: boolean;
  name: string;
  database: string;
  schema: string;
  host: string | null;
  port: number | null;
  size: number;
  version: string;
  tables: {
    name: string;
    kind: string;
    rows: number;
    bytes: number;
    columns: number;
  }[];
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
    let problem: Record<string, unknown> = {};
    try {
      problem = JSON.parse(text);
      code = String(
        problem.code ??
          Object.values((problem.errors as Record<string, string[]>) ?? {})
            .flat()
            .join(" "),
      );
    } catch {}
    throw new ApiError(String(code || "HTTP " + response.status), problem);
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
