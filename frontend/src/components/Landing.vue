<script setup lang="ts">
import { Layers, ArrowUpRight } from "@lucide/vue";
import { useI18n } from "vue-i18n";
const { locale } = useI18n();
</script>
<template>
  <main class="landing">
    <div class="brand">
      <span class="mark"><Layers /></span>QueryMind
    </div>
    <h1>
      {{
        locale === "tr"
          ? "Verilerinizden yanıt alın"
          : "Turn Your Data Into Answers"
      }}
    </h1>
    <p>
      {{
        locale === "tr"
          ? "Sentetik ticaret verilerini keşfedin, SQL sorguları çalıştırın ve sonuçları grafiklerle inceleyin."
          : "Explore a synthetic commerce database, run read-only SQL and turn results into charts."
      }}
    </p>
    <RouterLink to="/overview"
      >{{ locale === "tr" ? "Demoyu aç" : "Explore the demo" }}
      <ArrowUpRight :size="17"
    /></RouterLink>
    <section>
      <h2>{{ locale === "tr" ? "Örnek sorular" : "Example questions" }}</h2>
      <p>What was net revenue by month?</p>
      <p>En yüksek net geliri hangi şehir sağladı?</p>
    </section>
    <p>PostgreSQL · ASP.NET Core · Vue · MCP</p>
  </main>
</template>
<style scoped>
.landing {
  max-width: 880px;
  padding: clamp(30px, 8vw, 120px);
  margin: auto;
}
.landing h1 {
  font-size: clamp(50px, 8vw, 100px);
  max-width: 8em;
  line-height: 0.98;
  margin: 56px 0 20px;
}
.landing p {
  max-width: 480px;
}
.landing a {
  display: inline-flex;
  gap: 8px;
  color: white;
  text-decoration: none;
  padding: 12px 18px;
  border-radius: 8px;
  background: #ac4c2b;
}
.landing section {
  margin: 50px 0 20px;
}
</style>

