import { createApp, h, watchEffect } from "vue";
import { RouterView } from "vue-router";
import { createPinia } from "pinia";
import { VueQueryPlugin } from "@tanstack/vue-query";
import { i18n } from "./i18n";
import { router } from "./routes";
import { usePreferences } from "./preferences";
import "./style.css";
const pinia = createPinia();
const preferences = usePreferences(pinia);
watchEffect(() => {
  const language = i18n.global.locale.value;
  document.documentElement.lang = language;
  document.documentElement.dataset.theme = preferences.dark ? "dark" : "light";
  localStorage.setItem("qm-lang", language);
  localStorage.setItem("qm-dark", String(preferences.dark));
});
createApp({ render: () => h(RouterView) })
  .use(router)
  .use(pinia)
  .use(VueQueryPlugin)
  .use(i18n)
  .mount("#app");
