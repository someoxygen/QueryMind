import { test, expect } from "@playwright/test";
test("shows live commerce and switches language and theme", async ({
  page,
}) => {
  await page.goto("http://127.0.0.1:5173");
  await expect(
    page.getByRole("heading", { name: "Workspace overview" }),
  ).toBeVisible();
  await expect(page.getByText("4,783", { exact: true })).toBeVisible();
  await page.getByRole("button", { name: "Change theme" }).click();
  await expect(page.locator("html")).toHaveAttribute("data-theme", "dark");
  await page.getByRole("button", { name: "Language" }).click();
  await expect(
    page.getByRole("heading", { name: "Gelir eğilimi" }),
  ).toBeVisible();
});
test("anonymous editor requires a session", async ({ page }) => {
  await page.goto("http://127.0.0.1:5173");
  await expect(page.getByText("4,783", { exact: true })).toBeVisible();
  await page.getByRole("button", { name: "SQL editor", exact: true }).click();
  await expect(
    page.getByRole("heading", { name: "Sign in to open your workspace." }),
  ).toBeVisible();
});
