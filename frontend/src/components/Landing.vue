<script setup lang="ts">
import { Layers, ArrowUpRight, ChartNoAxesCombined, MapPin } from "@lucide/vue";
import { useI18n } from "vue-i18n";
const { locale } = useI18n();
</script>
<template>
  <main class="landing">
    <div class="landing-frame">
      <div class="contours" aria-hidden="true"></div>
      <div class="brand"><span class="mark"><Layers /></span>QueryMind</div>
      <div class="intro">
        <h1>{{ locale === "tr" ? "Verilerinizden yanıt alın" : "Turn Your Data Into Answers" }}</h1>
        <p>{{ locale === "tr"
          ? "Sentetik ticaret verilerini keşfedin, salt okunur SQL sorguları çalıştırın ve sonuçları grafiklerle inceleyin."
          : "Explore a synthetic commerce database, run read-only SQL and turn results into charts." }}</p>
        <RouterLink class="demo-link" to="/overview">
          {{ locale === "tr" ? "Demoyu aç" : "Explore the demo" }} <ArrowUpRight :size="17" />
        </RouterLink>
      </div>
    </div>
    <section>
      <h2>{{ locale === "tr" ? "Örnek sorular" : "Example questions" }}</h2>
      <div class="questions">
        <article><ChartNoAxesCombined />{{ locale === "tr" ? "Aylara göre net gelir ne kadardı?" : "What was net revenue by month?" }}</article>
        <article><MapPin />{{ locale === "tr" ? "En yüksek net geliri hangi şehir sağladı?" : "Which city generated the most net revenue?" }}</article>
      </div>
    </section>
    <p class="stack">PostgreSQL · ASP.NET Core · Vue · MCP</p>
  </main>
</template>
<style scoped>
.landing { max-width: 1250px; margin: auto; padding: clamp(16px, 4vw, 64px); }
.landing-frame { position: relative; isolation: isolate; overflow: hidden; padding: clamp(24px, 5vw, 72px); color: white; background: linear-gradient(115deg, #1b1c31, #423569); border-radius: 22px; }
.brand { padding: 0; }
.intro { margin-top: clamp(48px, 7vw, 104px); }
.landing h1 { max-width: 8em; font-size: clamp(48px, 7.5vw, 104px); line-height: 1; }
.intro p { max-width: 440px; margin: 22px 0; color: #d7d6e6; font-size: 16px; }
.demo-link { padding: 12px 18px; background: #d6ef84; color: #222a19; text-decoration: none; }
.demo-link:hover { background: #e6ffa0; }
section { margin-top: 30px; }
.questions { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 260px), 1fr)); gap: 16px; margin-top: 14px; }
.questions article { display: flex; align-items: center; gap: 14px; font-size: 15px; }
.questions svg { flex: none; color: var(--accent); }
.stack { margin-top: 22px; font-size: 12px; }
</style>
