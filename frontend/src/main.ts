import { createApp, h } from "vue";
import { RouterView } from "vue-router";
import { createPinia } from "pinia";
import { VueQueryPlugin } from "@tanstack/vue-query";
import { i18n } from "./i18n";
import { router } from "./routes";
import "./style.css";
createApp({ render: () => h(RouterView) })
  .use(router)
  .use(createPinia())
  .use(VueQueryPlugin)
  .use(i18n)
  .mount("#app");
