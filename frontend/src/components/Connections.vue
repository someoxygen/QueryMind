<script setup lang="ts">
import {
  CircleCheck,
  Code2,
  Database,
  LoaderCircle,
  Plug,
  Server,
  Table2,
  TriangleAlert,
  ArrowRightLeft,
  FlaskConical,
} from "@lucide/vue";
import { computed, onMounted, ref } from "vue";
import { useI18n } from "vue-i18n";
import { api, ApiError, type Workspace } from "../api";
const props = defineProps<{ wid: string; workspaces: Workspace[] }>(),
  emit = defineEmits<{ select: [id: string]; connected: [w: Workspace] }>(),
  { locale, t, te } = useI18n();
const tr = computed(() => locale.value === "tr");
const enabled = ref<boolean>(),
  host = ref("127.0.0.1"),
  port = ref(5432),
  database = ref(""),
  username = ref(""),
  password = ref(""),
  sslMode = ref("Prefer"),
  name = ref(""),
  schema = ref(""),
  schemas = ref<{ name: string; tables: number }[]>(),
  version = ref(""),
  error = ref(""),
  busy = ref(false);
const current = computed(() =>
  props.workspaces.find((w) => w.id === props.wid),
);
const login = () => ({
  name: name.value || database.value,
  host: host.value.trim(),
  port: Number(port.value),
  database: database.value.trim(),
  username: username.value,
  password: password.value,
  schema: schema.value || null,
  sslMode: sslMode.value,
});
async function act(fn: () => Promise<void>) {
  busy.value = true;
  error.value = "";
  try {
    await fn();
  } catch (e) {
    const code = e instanceof Error ? e.message : "request_failed";
    const detail = e instanceof ApiError ? e.problem.detail : undefined;
    error.value =
      (te(code) ? t(code) : code) +
      (typeof detail === "string" ? ": " + detail : "");
  } finally {
    busy.value = false;
  }
}
// Any change to the login invalidates an earlier test, so the schema list is only offered for what was tested.
function edited() {
  schemas.value = undefined;
  schema.value = "";
}
async function probe() {
  const found = await api<{
    version: string;
    schemas: { name: string; tables: number }[];
  }>("/workspaces/databases/probe", { ...login(), schema: null });
  schemas.value = found.schemas;
  version.value = found.version;
  schema.value =
    found.schemas.find((s) => s.name === "public")?.name ??
    found.schemas[0]?.name ??
    "";
  if (!name.value) name.value = database.value;
}
async function connect() {
  try {
    const w = await api<Workspace>("/workspaces/databases", login());
    edited();
    name.value = "";
    emit("connected", w);
  } catch (e) {
    edited();
    throw e;
  } finally {
    password.value = "";
  }
}
onMounted(() =>
  act(async () => {
    enabled.value = (
      await api<{ enabled: boolean }>("/workspaces/databases/status")
    ).enabled;
  }),
);
</script>
<template>
  <article>
    <div class="cardhead">
      <div class="card-title">
        <span class="card-icon"><Database :size="17" /></span>
        <div>
          <h2>
            {{ current?.database ? current.database.name : t("demo") }}
          </h2>
          <small>{{
            current?.database
              ? current.database.host +
                ":" +
                current.database.port +
                " / " +
                current.database.database +
                " · " +
                current.database.schema
              : "PostgreSQL · querymind_demo · commerce"
          }}</small>
        </div>
      </div>
      <span class="status-pill ok"
        ><CircleCheck :size="13" />{{
          tr ? "Şu an kullanılıyor" : "In use"
        }}</span
      >
    </div>
    <p class="source-note">
      {{
        current?.database
          ? tr
            ? "Bütün ekranlar ve AI asistanı bu veritabanıyla çalışıyor. AI yalnızca şemayı görür, tablolardaki verileri görmez. Veriyi değiştiren sorgular onayınız olmadan çalışmaz."
            : "Every screen and the AI assistant use this database. The AI sees its schema only, never its data. Queries that change data never run without your confirmation."
          : tr
            ? "Veritabanı seçilmediği için sentetik ticaret demosu kullanılıyor. Kendi veritabanınızı aşağıdan bağlayabilirsiniz."
            : "No database is selected, so the synthetic commerce demo is used. Connect your own database below."
      }}
    </p>
    <div class="actions connection-actions">
      <RouterLink class="link-button" to="/schema"
        ><Table2 :size="14" />{{ t("schema") }}</RouterLink
      ><RouterLink class="link-button" to="/sql"
        ><Code2 :size="14" />{{ t("sql") }}</RouterLink
      >
    </div>
  </article>
  <article>
    <div class="cardhead">
      <div class="card-title">
        <span class="card-icon"><ArrowRightLeft :size="17" /></span>
        <div>
          <h2>{{ tr ? "Veritabanlarınız" : "Your databases" }}</h2>
          <small>{{
            tr
              ? "Her veritabanının kendi geçmişi, kayıtlı sorguları ve raporları vardır."
              : "Each database keeps its own history, saved queries and reports."
          }}</small>
        </div>
      </div>
    </div>
    <ul class="member-list source-list">
      <li
        v-for="w in workspaces"
        :key="w.id"
        :class="{ current: w.id === wid }"
      >
        <span class="source-icon" :class="{ demo: !w.database }"
          ><component :is="w.database ? Server : FlaskConical" :size="15"
        /></span>
        <span class="source-text">
          <strong>{{ w.name }}</strong>
          <small>{{
            w.database
              ? w.database.host +
                ":" +
                w.database.port +
                " / " +
                w.database.database +
                " · " +
                w.database.schema
              : t("demo")
          }}</small>
        </span>
        <span v-if="w.id === wid" class="status-pill ok">{{
          tr ? "Seçili" : "Selected"
        }}</span>
        <button v-else @click="emit('select', w.id)">
          {{ tr ? "Kullan" : "Use" }}
        </button>
      </li>
    </ul>
  </article>
  <article>
    <div class="cardhead">
      <div class="card-title">
        <span class="card-icon"><Plug :size="17" /></span>
        <div>
          <h2>{{ tr ? "Veritabanı bağla" : "Connect a database" }}</h2>
          <small>{{
            tr
              ? "PostgreSQL bağlantı bilgileri sunucuda şifreli saklanır ve AI servislerine gönderilmez."
              : "PostgreSQL logins are stored encrypted on the server and never sent to AI services."
          }}</small>
        </div>
      </div>
    </div>
    <div v-if="enabled === false" class="banner info">
      <TriangleAlert :size="16" /><span>{{
        tr
          ? "Veritabanı bağlama kapalı. .env dosyasında ENABLE_CUSTOM_DATABASE_CONNECTIONS=true ve DATA_ENCRYPTION_KEY ayarlayın."
          : "Connecting databases is off. Set ENABLE_CUSTOM_DATABASE_CONNECTIONS=true and DATA_ENCRYPTION_KEY in .env."
      }}</span>
    </div>
    <form
      v-else
      class="inlineform form-grid connect-form"
      @submit.prevent="act(schemas ? connect : probe)"
    >
      <label
        >{{ tr ? "Sunucu" : "Host"
        }}<input
          v-model="host"
          required
          maxlength="253"
          autocomplete="off"
          @input="edited" /></label
      ><label
        >Port<input
          v-model.number="port"
          type="number"
          min="1"
          max="65535"
          required
          @input="edited" /></label
      ><label
        >{{ tr ? "Veritabanı adı" : "Database"
        }}<input
          v-model="database"
          required
          maxlength="63"
          autocomplete="off"
          @input="edited" /></label
      ><label
        >{{ tr ? "Kullanıcı" : "Username"
        }}<input
          v-model="username"
          required
          maxlength="63"
          autocomplete="off"
          @input="edited" /></label
      ><label
        >{{ t("password")
        }}<input
          v-model="password"
          type="password"
          maxlength="500"
          autocomplete="new-password"
          @input="edited" /></label
      ><label
        >SSL<select v-model="sslMode" @change="edited">
          <option value="Prefer">
            {{ tr ? "Varsa kullan (Prefer)" : "Prefer" }}
          </option>
          <option value="Disable">{{ tr ? "Kapalı" : "Disable" }}</option>
          <option value="Require">{{ tr ? "Zorunlu" : "Require" }}</option>
          <option value="VerifyFull">
            {{ tr ? "Zorunlu + sertifika doğrula" : "Verify full" }}
          </option>
        </select></label
      >
      <template v-if="schemas">
        <div class="banner info probe-ok">
          <CircleCheck :size="16" /><span
            >{{ tr ? "Bağlantı başarılı" : "Connected" }} · PostgreSQL
            {{ version }}</span
          >
        </div>
        <label
          >{{ tr ? "Şema" : "Schema"
          }}<select v-model="schema" required>
            <option v-for="s in schemas" :key="s.name" :value="s.name">
              {{ s.name }} ({{ s.tables }} {{ tr ? "tablo" : "tables" }})
            </option>
          </select></label
        ><label
          >{{ tr ? "Görünen ad" : "Display name"
          }}<input v-model="name" required maxlength="80"
        /></label>
      </template>
      <div class="actions connect-actions">
        <button v-if="!schemas" class="outline" :disabled="busy">
          <LoaderCircle v-if="busy" :size="14" class="spin" /><Plug
            v-else
            :size="14"
          />{{ tr ? "Bağlantıyı test et" : "Test connection" }}
        </button>
        <template v-else>
          <button class="primary" :disabled="busy || !schema">
            <LoaderCircle v-if="busy" :size="14" class="spin" /><Database
              v-else
              :size="14"
            />{{ tr ? "Bağlan ve kullan" : "Connect and use" }}</button
          ><button type="button" :disabled="busy" @click="edited">
            {{ t("cancel") }}
          </button>
        </template>
      </div>
    </form>
    <div v-if="error" role="alert" class="banner error">
      <TriangleAlert :size="16" /><span>{{ error }}</span>
    </div>
  </article>
</template>
