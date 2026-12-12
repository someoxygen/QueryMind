<script setup lang="ts">
import { ref } from "vue";
import { api } from "../api";
import { useI18n } from "vue-i18n";
const props = defineProps<{ wid: string }>(),
  { locale, t } = useI18n();
const text = ref(""),
  hits = ref<{ id: string; title: string; body: string }[]>([]),
  hybrid = ref(false),
  busy = ref(false),
  status = ref("");
const path = () => "/workspaces/" + props.wid;
async function run(kind: "find" | "index" | "refresh") {
  if (busy.value) return;
  busy.value = true;
  status.value = "";
  try {
    if (kind === "find") {
      hits.value = await api(
        path() + "/retrieval" + (hybrid.value ? "/hybrid" : ""),
        { text: text.value },
      );
      if (!hits.value.length) status.value = t("empty");
    } else if (kind === "refresh") {
      const r = await api<{ tables: number; columns: number }>(
        path() + "/schema/refresh",
        {},
      );
      status.value = r.tables + " tables · " + r.columns + " columns";
    } else {
      const r = await api<{ indexed: number }>(path() + "/retrieval/index", {});
      status.value = String(r.indexed) + " indexed";
    }
  } catch (e) {
    status.value =
      e instanceof Error
        ? e.message === "free_ai_unavailable"
          ? t(e.message)
          : e.message
        : "request_failed";
  } finally {
    busy.value = false;
  }
}
</script>
<template>
  <article>
    <h2>
      {{ locale === "tr" ? "Bilgi tabanında arama" : "Knowledge retrieval" }}
    </h2>
    <form class="inlineform" @submit.prevent="run('find')">
      <label
        >{{ t("search")
        }}<input v-model="text" required maxlength="2000" /></label
      ><label
        ><span
          ><input type="checkbox" v-model="hybrid" />
          {{ locale === "tr" ? "Hibrit arama" : "Hybrid search" }}</span
        ></label
      ><button class="outline" :disabled="busy">{{ t("search") }}</button>
    </form>
    <div class="actions">
      <button :disabled="busy" @click="run('refresh')">
        {{ locale === "tr" ? "Şemayı indeksle" : "Index schema" }}</button
      ><button :disabled="busy" @click="run('index')">
        {{ locale === "tr" ? "Embedding oluştur" : "Generate embeddings" }}
      </button>
    </div>
    <p role="status">{{ status }}</p>
    <details v-for="h in hits" :key="h.id">
      <summary>{{ h.title }}</summary>
      <p>{{ h.body }}</p>
    </details>
  </article>
</template>
