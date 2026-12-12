<script setup lang="ts">
import { ref, onMounted } from "vue";
import { useI18n } from "vue-i18n";
import { api, type Dataset } from "../api";
import ResultView from "./ResultView.vue";
const props = defineProps<{ wid: string }>(),
  { locale, t } = useI18n();
const list = ref<{
    enabled: boolean;
    endpoints: string[];
    targets: { id: string; name: string; endpoint: string }[];
  }>(),
  name = ref(""),
  endpoint = ref(""),
  username = ref(""),
  password = ref(""),
  id = ref(""),
  sql = ref(""),
  result = ref<Dataset>(),
  error = ref(""),
  busy = ref(false),
  columns = ref<{ table: string; name: string; type: string }[]>([]);
const path = () => "/workspaces/" + props.wid + "/connections";
async function load() {
  list.value = await api(path());
  endpoint.value = list.value?.endpoints[0] ?? "";
}
async function act(fn: () => Promise<void>) {
  busy.value = true;
  error.value = "";
  try {
    await fn();
  } catch (e) {
    error.value = e instanceof Error ? e.message : "request_failed";
  } finally {
    busy.value = false;
  }
}
async function add() {
  try {
    await api(path(), {
      name: name.value,
      endpoint: endpoint.value,
      username: username.value,
      password: password.value,
    });
    await load();
  } finally {
    password.value = "";
  }
}
async function schema() {
  result.value = undefined;
  columns.value = await api(path() + "/" + id.value + "/schema");
  sql.value = columns.value[0]
    ? "SELECT * FROM " + columns.value[0].table + " LIMIT 25"
    : "";
}
onMounted(() => act(load));
</script>
<template>
  <article>
    <h2>{{ t("demo") }}</h2>
    <p>PostgreSQL · commerce · {{ t("ready") }}</p>
    <RouterLink to="/schema">{{ t("schema") }}</RouterLink>
  </article>
  <article v-if="list?.enabled">
    <h2>{{ locale === "tr" ? "Özel bağlantı" : "Private connection" }}</h2>
    <form class="inlineform" @submit.prevent="act(add)">
      <label>{{ t("name") }}<input required v-model="name" /></label
      ><label
        >Endpoint<select v-model="endpoint" required>
          <option v-for="e in list.endpoints" :key="e">{{ e }}</option>
        </select></label
      ><label>PostgreSQL role<input v-model="username" required /></label
      ><label
        >{{ t("password")
        }}<input
          v-model="password"
          type="password"
          required
          autocomplete="off" /></label
      ><button class="outline" :disabled="busy">
        {{ locale === "tr" ? "Test et ve kaydet" : "Test and save" }}
      </button>
    </form>
    <select
      v-if="list.targets.length"
      v-model="id"
      @change="act(schema)"
      aria-label="Connection"
    >
      <option disabled value="">PostgreSQL</option>
      <option
        v-for="target in list.targets"
        :key="target.id"
        :value="target.id"
      >
        {{ target.name }}
      </option></select
    ><template v-if="id">
      <pre>{{
        columns.map((c) => c.table + "." + c.name + " · " + c.type).join("\n")
      }}</pre>
      <textarea v-model="sql" aria-label="SQL" /><button
        class="primary"
        :disabled="busy"
        @click="
          act(async () => {
            result = await api(path() + '/' + id + '/query', { sql });
          })
        "
      >
        {{ t("run") }}
      </button></template
    ><ResultView v-if="result" :data="result" />
  </article>
  <p role="status">{{ busy ? t("loading") : error }}</p>
</template>
