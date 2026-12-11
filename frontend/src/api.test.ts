import { expect, it } from "vitest";
import { csv } from "./api";
it("quotes commas, embedded quotes, and neutralizes formula text", () => {
  expect(csv({ columns: ["value"], rows: [["=1+1"], ['x,"y"'], [-2]] })).toBe(
    '"value"\r\n"\'=1+1"\r\n"x,""y"""\r\n"-2"',
  );
});
