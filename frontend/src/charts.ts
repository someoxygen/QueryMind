import type { Dataset } from "./api";
export type ChartType =
  | "table"
  | "bar"
  | "horizontal_bar"
  | "stacked_bar"
  | "line"
  | "area"
  | "pie"
  | "donut"
  | "scatter"
  | "kpi";
export function chartTypes(data: Dataset): ChartType[] {
  const rows = data.rows,
    choices: ChartType[] = ["table"];
  if (!rows.length) return choices;
  const numeric = data.columns.map((_, i) =>
    rows.every((r) => typeof r[i] === "number"),
  );
  if (rows.length === 1 && numeric.some(Boolean)) choices.push("kpi");
  if (data.columns.length < 2 || !numeric[1]) return choices;
  choices.push("bar", "horizontal_bar", "line", "area");
  if (rows.length <= 24 && rows.every((r) => Number(r[1]) >= 0))
    choices.push("pie", "donut");
  if (numeric[0]) choices.push("scatter");
  if (numeric.slice(1).filter(Boolean).length > 1) choices.push("stacked_bar");
  return choices;
}
