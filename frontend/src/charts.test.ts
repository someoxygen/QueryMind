import { expect, it } from "vitest";
import { chartTypes } from "./charts";
it("requires numeric data and rejects negative pie slices", () => {
  expect(
    chartTypes({ columns: ["label", "v"], rows: [["a", "text"]] }),
  ).toEqual(["table"]);
  expect(
    chartTypes({ columns: ["label", "v"], rows: [["a", -1]] }),
  ).not.toContain("pie");
  expect(chartTypes({ columns: ["label", "v"], rows: [["a", 2]] })).toContain(
    "kpi",
  );
});
