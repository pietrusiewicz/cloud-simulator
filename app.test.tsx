// @vitest-environment jsdom
import React from "react";
import { test, expect, vi } from "vitest";
import { render, screen, fireEvent } from "@testing-library/react";
import App from "./App";
vi.mock("@tauri-apps/api/core", () => ({
  isTauri: () => true,
  invoke: async (key: string) =>
    key === "host"
      ? { cpu: 2, ready: true }
      : key === "boot"
        ? "CLOUD_READY Linux"
        : "Lab",
}));
test("boot and navigation", async () => {
  render(<App />);
  await screen.findByText("2");
  fireEvent.click(screen.getByText("Uruchom maszynę"));
  await screen.findByText(/CLOUD_READY/);
  fireEvent.click(screen.getByText("Ustawienia"));
  expect(screen.getByDisplayValue("Lab")).toBeTruthy();
});
