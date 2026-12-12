import { defineStore } from "pinia";
export const usePreferences = defineStore("preferences", {
  state: () => ({ dark: localStorage.getItem("qm-dark") === "true" }),
});
