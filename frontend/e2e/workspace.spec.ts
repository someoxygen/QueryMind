import { test, expect } from "@playwright/test";
import { randomUUID } from "node:crypto";
test("register, run SQL, save a report and create dashboard", async ({
  page,
}) => {
  await page.goto("http://127.0.0.1:5173");
  await page.getByRole("button", { name: "Sign in", exact: true }).click();
  const dialog = page.getByRole("dialog");
  await dialog.getByRole("button", { name: "Create account" }).click();
  await dialog.getByLabel("Email").fill(randomUUID() + "@example.invalid");
  await dialog.getByLabel("Password").fill(randomUUID() + "!Aa2");
  await dialog.getByRole("button", { name: "Create account" }).click();
  await expect(dialog).toBeHidden();
  await page.getByRole("button", { name: "SQL editor", exact: true }).click();
  await expect(page.locator(".monaco-editor")).toBeVisible();
  await page.getByRole("button", { name: "Run query" }).click();
  await expect(
    page.getByRole("heading", { name: "Results · 25" }),
  ).toBeVisible();
  await page.getByRole("button", { name: "Save report" }).click();
  await dialog.getByLabel("Name").fill("Latest commerce orders");
  await dialog.getByRole("button", { name: "Save report" }).click();
  await expect(dialog).toBeHidden();
  await page.getByRole("button", { name: "Dashboards", exact: true }).click();
  await page.getByLabel("Name", { exact: true }).fill("Order desk");
  await page.getByLabel("Latest commerce orders").check();
  await page.getByRole("button", { name: "Create dashboard" }).click();
  await page.getByRole("button", { name: "Order desk" }).click();
  await expect(
    page.getByRole("heading", { name: "Latest commerce orders" }),
  ).toBeVisible();
});

