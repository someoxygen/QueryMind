<script setup lang="ts">
import {
  FileText,
  Inbox,
  Info,
  LayoutGrid,
  LoaderCircle,
  PanelsTopLeft,
  Plus,
  TriangleAlert,
} from "@lucide/vue";
import { ref, onMounted } from "vue";
import { useI18n } from "vue-i18n";
import { api, type Asset, type Dataset } from "../api";
import Trend from "./Trend.vue";
import DataGrid from "./DataGrid.vue";
const props = defineProps<{ wid: string }>();
const { locale, t } = useI18n();
const reports = ref<Asset[]>([]),
  boards = ref<Asset[]>([]),
  selected = ref<string[]>([]),
  name = ref(""),
  error = ref(""),
  loading = ref(false),
  display = ref<{ title: string; data: Dataset }[]>([]);
const path = () => "/workspaces/" + props.wid;
async function load() {
  reports.value = await api(path() + "/assets/report");
  boards.value = await api(path() + "/assets/dashboard");
}
async function act(f: () => Promise<void>) {
  loading.value = true;
  error.value = "";
  try {
    await f();
  } catch (e) {
    error.value = e instanceof Error ? e.message : "request_failed";
  } finally {
    loading.value = false;
  }
}
async function save() {
  await api(path() + "/boards", { name: name.value, reports: selected.value });
  await load();
  name.value = "";
  selected.value = [];
}
async function open(b: Asset) {
  display.value = [];
  for (const id of JSON.parse(b.body) as string[]) {
    const r = reports.value.find((x) => x.id === id);
    if (r)
      display.value.push({
        title: r.title,
        data: await api(path() + "/query", { sql: r.body }),
      });
  }
}
onMounted(() => act(load));
</script>
<template>
  <article>
    <div class="cardhead">
      <div class="card-title">
        <span class="card-icon"><PanelsTopLeft :size="17" /></span>
        <h2>{{ t("dashboards") }}</h2>
        <span v-if="boards.length" class="count-chip">{{ boards.length }}</span>
      </div>
    </div>
    <div v-if="!boards.length" class="empty">
      <Inbox :size="26" /><span>{{ t("empty") }}</span>
    </div>
    <div v-else class="board-list">
      <button
        v-for="b in boards"
        :key="b.id"
        class="board-button"
        :disabled="loading"
        @click="act(() => open(b))"
      >
        <LayoutGrid :size="15" />{{ b.title }}
      </button>
    </div>
    <form
      v-if="reports.length"
      class="inlineform board-form"
      @submit.prevent="act(save)"
    >
      <label
        >{{ t("name") }}<input v-model="name" required maxlength="120"
      /></label>
      <div class="check-grid">
        <label v-for="r in reports" :key="r.id" class="check-card"
          ><span
            ><input type="checkbox" v-model="selected" :value="r.id" />
            {{ r.title }}</span
          ></label
        >
      </div>
      <button
        class="primary"
        :disabled="loading || !selected.length || selected.length > 8"
      >
        <Plus :size="14" />{{
          locale === "tr" ? "Pano oluştur" : "Create dashboard"
        }}
      </button>
    </form>
    <div v-else class="banner info">
      <Info :size="16" /><span>{{
        locale === "tr"
          ? "Pano oluşturmak için SQL editöründen bir rapor kaydedin."
          : "Save a report from the SQL editor to build a dashboard."
      }}</span>
    </div>
    <div v-if="loading" role="status" class="banner loading">
      <LoaderCircle :size="16" class="spin" /><span>{{ t("loading") }}</span>
    </div>
    <div v-else-if="error" role="status" class="banner error">
      <TriangleAlert :size="16" /><span>{{ error }}</span>
    </div>
  </article>
  <div class="board-widgets">
    <article v-for="w in display" :key="w.title">
      <div class="cardhead">
        <div class="card-title">
          <span class="card-icon"><FileText :size="17" /></span>
          <h2>{{ w.title }}</h2>
        </div>
      </div>
      <Trend
        v-if="w.data.rows.length && typeof w.data.rows[0]?.[1] === 'number'"
        :data="w.data"
        :locale="locale"
      /><DataGrid :data="w.data" :locale="locale" />
    </article>
  </div>
</template>
