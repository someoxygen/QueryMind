import { createRouter, createWebHashHistory } from "vue-router";
import App from "./App.vue";
export const pages = [
  "overview",
  "assistant",
  "sql",
  "schema",
  "databases",
  "knowledge",
  "history",
  "query",
  "report",
  "mcp",
  "usage",
  "dashboards",
  "settings",
];
export const router = createRouter({
  history: createWebHashHistory(),
  routes: [
    { path: "/", redirect: "/overview" },
    { path: "/welcome", component: () => import("./components/Landing.vue") },
    {
      path: "/:page",
      component: App,
      beforeEnter: (to) =>
        pages.includes(String(to.params.page)) || "/overview",
    },
  ],
});
