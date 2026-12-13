<script setup lang="ts">
import { Cpu, Info, RefreshCw, Search } from "@lucide/vue";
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
    <div class="cardhead">
      <div class="card-title">
        <span class="card-icon"><Search :size="17" /></span>
        <div>
          <h2>
            {{
              locale === "tr" ? "Bilgi tabanında arama" : "Knowledge retrieval"
            }}
          </h2>
          <small>{{
            locale === "tr"
              ? "Asistanın kullandığı aramayı burada deneyin."
              : "Try the search the assistant uses."
          }}</small>
        </div>
      </div>
      <div class="actions">
        <button :disabled="busy" @click="run('refresh')">
          <RefreshCw :size="14" />{{
            locale === "tr" ? "Şemayı indeksle" : "Index schema"
          }}</button
        ><button :disabled="busy" @click="run('index')">
          <Cpu :size="14" />{{
            locale === "tr" ? "Embedding oluştur" : "Generate embeddings"
          }}
        </button>
      </div>
    </div>
    <form class="inlineform retrieval-form" @submit.prevent="run('find')">
      <label
        >{{ t("search")
        }}<input v-model="text" required maxlength="2000" /></label
      ><label class="toggle"
        ><span
          ><input type="checkbox" v-model="hybrid" />
          {{ locale === "tr" ? "Hibrit arama" : "Hybrid search" }}</span
        ></label
      ><button class="outline" :disabled="busy">
        <Search :size="14" />{{ t("search") }}
      </button>
    </form>
    <div v-if="status" role="status" class="banner info">
      <Info :size="16" /><span>{{ status }}</span>
    </div>
    <div class="asset-list">
      <details v-for="h in hits" :key="h.id" class="asset">
        <summary>
          <span class="asset-title">{{ h.title }}</span>
        </summary>
        <p>{{ h.body }}</p>
      </details>
    </div>
  </article>
</template>
