<script setup lang="ts">
import {
  CircleCheck,
  Code2,
  Database,
  LoaderCircle,
  Play,
  Plug,
  Table2,
  TriangleAlert,
} from "@lucide/vue";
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
    <div class="cardhead">
      <div class="card-title">
        <span class="card-icon"><Database :size="17" /></span>
        <div>
          <h2>{{ t("demo") }}</h2>
          <small>PostgreSQL · commerce</small>
        </div>
      </div>
      <span class="status-pill ok"
        ><CircleCheck :size="13" />{{ t("ready") }}</span
      >
    </div>
    <div class="actions connection-actions">
      <RouterLink class="link-button" to="/schema"
        ><Table2 :size="14" />{{ t("schema") }}</RouterLink
      ><RouterLink class="link-button" to="/sql"
        ><Code2 :size="14" />{{ t("sql") }}</RouterLink
      >
    </div>
  </article>
  <article v-if="list?.enabled">
    <div class="cardhead">
      <div class="card-title">
        <span class="card-icon"><Plug :size="17" /></span>
        <div>
          <h2>
            {{ locale === "tr" ? "Özel bağlantı" : "Private connection" }}
          </h2>
          <small>{{
            locale === "tr"
              ? "Kimlik bilgileri sunucuda saklanır, AI servislerine gönderilmez."
              : "Credentials stay on the server and are never sent to AI services."
          }}</small>
        </div>
      </div>
    </div>
    <form class="inlineform form-grid" @submit.prevent="act(add)">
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
        <Plug :size="14" />{{
          locale === "tr" ? "Test et ve kaydet" : "Test and save"
        }}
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
      <textarea v-model="sql" aria-label="SQL" class="code" /><button
        class="primary"
        :disabled="busy"
        @click="
          act(async () => {
            result = await api(path() + '/' + id + '/query', { sql });
          })
        "
      >
        <Play :size="14" />{{ t("run") }}
      </button></template
    ><ResultView v-if="result" :data="result" />
  </article>
  <div v-if="busy" role="status" class="banner loading">
    <LoaderCircle :size="16" class="spin" /><span>{{ t("loading") }}</span>
  </div>
  <div v-else-if="error" role="status" class="banner error">
    <TriangleAlert :size="16" /><span>{{ error }}</span>
  </div>
</template>
