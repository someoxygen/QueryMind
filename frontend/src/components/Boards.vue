<script setup lang="ts">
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
    <h2>{{ t("dashboards") }}</h2>
    <p v-if="!boards.length">{{ t("empty") }}</p>
    <button
      v-for="b in boards"
      :key="b.id"
      :disabled="loading"
      @click="act(() => open(b))"
    >
      {{ b.title }}
    </button>
    <form v-if="reports.length" class="inlineform" @submit.prevent="act(save)">
      <label
        >{{ t("name") }}<input v-model="name" required maxlength="120" /></label
      ><label v-for="r in reports" :key="r.id"
        ><span
          ><input type="checkbox" v-model="selected" :value="r.id" />
          {{ r.title }}</span
        ></label
      ><button
        class="primary"
        :disabled="loading || !selected.length || selected.length > 8"
      >
        {{ locale === "tr" ? "Pano oluştur" : "Create dashboard" }}
      </button>
    </form>
    <p v-else>
      {{
        locale === "tr"
          ? "Pano oluşturmak için SQL editöründen bir rapor kaydedin."
          : "Save a report from the SQL editor to build a dashboard."
      }}
    </p>
    <p role="status">{{ loading ? t("loading") : error }}</p>
  </article>
  <article v-for="w in display" :key="w.title">
    <h2>{{ w.title }}</h2>
    <Trend
      v-if="w.data.rows.length && typeof w.data.rows[0]?.[1] === 'number'"
      :data="w.data"
      :locale="locale"
    /><DataGrid :data="w.data" :locale="locale" />
  </article>
</template>
