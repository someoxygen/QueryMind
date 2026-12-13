<script setup lang="ts">
import Dialog from "./components/ui/dialog/Dialog.vue";
import {
  DialogPortal,
  DialogOverlay,
  DialogContent,
  DialogTitle,
} from "reka-ui";
import {
  computed,
  nextTick,
  onMounted,
  ref,
  watch,
  defineAsyncComponent,
  type Component,
} from "vue";
import { useRoute, useRouter } from "vue-router";
import { storeToRefs } from "pinia";
import { useQueryClient } from "@tanstack/vue-query";
import { usePreferences } from "./preferences";
import { useI18n } from "vue-i18n";
import {
  Layers,
  LayoutDashboard,
  Database,
  Code2,
  BookOpen,
  History,
  Bookmark,
  FileText,
  Sparkles,
  Waypoints,
  Activity,
  Sun,
  Moon,
  ArrowUpRight,
  PanelLeft,
  ChevronRight,
  ChartNoAxesCombined,
  ShoppingBag,
  Receipt,
  Undo2,
  CalendarDays,
  LogIn,
  ShieldCheck,
  Play,
  Globe,
  Menu,
  MapPin,
  Settings,
  PanelsTopLeft,
  Search,
  Download,
  Gauge,
  Send,
  Table2,
  Inbox,
  LoaderCircle,
  TriangleAlert,
  Info,
  Clock,
  Plus,
  FileUp,
  Braces,
  Terminal,
  Plug,
} from "@lucide/vue";
import {
  api,
  ApiError,
  setToken,
  csv,
  agentStream,
  type Asset,
  type DatabaseSummary,
  type Dataset,
  type Overview,
  type Workspace,
} from "./api";
const Trend = defineAsyncComponent(() => import("./components/Trend.vue"));
const SqlEditor = defineAsyncComponent(
  () => import("./components/SqlEditor.vue"),
);
const Connections = defineAsyncComponent(
  () => import("./components/Connections.vue"),
);
const RetrievalPanel = defineAsyncComponent(
  () => import("./components/RetrievalPanel.vue"),
);
const AdminPanel = defineAsyncComponent(
  () => import("./components/AdminPanel.vue"),
);
const WorkspaceSettings = defineAsyncComponent(
  () => import("./components/WorkspaceSettings.vue"),
);
const Boards = defineAsyncComponent(() => import("./components/Boards.vue"));
const DatabaseOverview = defineAsyncComponent(
  () => import("./components/DatabaseOverview.vue"),
);
import ResultView from "./components/ResultView.vue";
import DataGrid from "./components/DataGrid.vue";
import AgentRun, { type AgentStep } from "./components/AgentRun.vue";
const { t, locale, te } = useI18n();
const route = useRoute(),
  router = useRouter(),
  cache = useQueryClient(),
  { dark } = storeToRefs(usePreferences());
const approval = ref<string>(),
  // A data-changing query waiting for the user's decision in the confirmation dialog.
  writeApproval = ref<{ id: string; sql: string }>(),
  approvalOutput = ref(""),
  relations = ref<Dataset>();
const thread = ref<string>(),
  timeline = ref<AgentStep[]>([]),
  runStatus = ref<"running" | "done" | "failed">("running"),
  runEnded = ref<number>(),
  copied = ref(false),
  answerSql = ref("");
const groups = [
  {
    title: "workspace",
    items: [
      ["overview", LayoutDashboard],
      ["assistant", Sparkles],
      ["sql", Code2],
      ["databases", Layers],
      ["schema", Database],
    ],
  },
  {
    title: "library",
    items: [
      ["history", History],
      ["query", Bookmark],
      ["dashboards", PanelsTopLeft],
      ["report", FileText],
      ["knowledge", BookOpen],
    ],
  },
  {
    title: "explore",
    items: [
      ["mcp", Waypoints],
      ["usage", Activity],
      ["settings", Settings],
    ],
  },
] as const;
const page = computed(() => String(route.params.page ?? "overview")),
  menuToggle = ref<HTMLButtonElement>(),
  navigation = ref<HTMLElement>(),
  menu = ref(false),
  auth = ref(false),
  register = ref(false),
  signed = ref(false),
  email = ref(""),
  password = ref("");
const workspaces = ref<Workspace[]>([]),
  wid = ref(""),
  newName = ref(""),
  dialog = ref(""),
  title = ref(""),
  body = ref(""),
  error = ref(""),
  notice = ref(""),
  busy = ref(false),
  overview = ref<Overview>(),
  bar = ref(false);
const sql = ref("SELECT * FROM commerce.orders ORDER BY id DESC LIMIT 25"),
  result = ref<Dataset>(),
  assets = ref<Asset[]>([]),
  schema = ref<{ table: string; name: string; type: string }[]>([]),
  templates = ref<string[]>([]),
  search = ref(""),
  question = ref(""),
  answer = ref(""),
  citations = ref<string[]>([]),
  tools = ref<{ name: string; jsonSchema: unknown }[]>([]),
  tool = ref(""),
  args = ref("{}"),
  output = ref(""),
  usage = ref<Dataset>(),
  providers = ref<string[]>([]);
const isAdmin = ref(false),
  dbSummary = ref<DatabaseSummary>();
// The selected workspace decides the database: its connected one, or the demo when it has none.
const current = computed(() =>
    workspaces.value.find((w) => w.id === wid.value),
  ),
  connected = computed(() => Boolean(current.value?.database));
const starterSql = () =>
  connected.value
    ? "SELECT table_name, table_type FROM information_schema.tables WHERE table_schema = current_schema() ORDER BY 1"
    : "SELECT * FROM commerce.orders ORDER BY id DESC LIMIT 25";
watch(wid, (id) => {
  if (id) localStorage.setItem("qm-workspace", id);
});
const path = () => "/workspaces/" + wid.value;
const names = computed(() =>
  [...new Set(schema.value.map((c) => c.table))].filter((n) =>
    n.includes(search.value.toLowerCase()),
  ),
);
const pageIcons = new Map<string, Component>(
  groups.flatMap((g) => g.items.map(([id, icon]) => [id, icon] as const)),
);
const pageIcon = computed(() => pageIcons.get(page.value) ?? LayoutDashboard);
const columnsOf = (table: string) =>
  schema.value.filter((x) => x.table === table);
const metricIcons = [ChartNoAxesCombined, ShoppingBag, Receipt, Undo2];
const cash = (n: number) =>
  new Intl.NumberFormat(locale.value, {
    style: "currency",
    currency: "USD",
    maximumFractionDigits: 0,
  }).format(n);
async function toggleMenu() {
  menu.value = !menu.value;
  if (menu.value) {
    await nextTick();
    navigation.value
      ?.querySelector<HTMLButtonElement>("button.active")
      ?.focus();
  } else {
    menuToggle.value?.focus();
  }
}
async function operation(fn: () => Promise<void>) {
  if (busy.value) return;
  busy.value = true;
  error.value = "";
  notice.value = "";
  try {
    await fn();
  } catch (e) {
    const msg = e instanceof Error ? e.message : "request_failed";
    const detail = e instanceof ApiError ? e.problem.detail : undefined;
    error.value =
      (te(msg) ? t(msg) : msg) +
      (typeof detail === "string" ? ": " + detail : "");
  } finally {
    busy.value = false;
  }
}
async function load() {
  assets.value = [];
  output.value = "";
  search.value = "";
  if (page.value === "overview" && signed.value && connected.value) {
    dbSummary.value = await api<DatabaseSummary>(path() + "/database");
    return;
  }
  if (page.value === "overview") {
    overview.value = await cache.fetchQuery({
      queryKey: ["public-commerce-overview"],
      queryFn: () => api<Overview>("/overview"),
      staleTime: 60000,
    });
    return;
  }
  if (!wid.value) return;
  if (page.value === "sql") templates.value = await api(path() + "/templates");
  if (["history", "query", "report", "knowledge"].includes(page.value))
    assets.value = await api(path() + "/assets/" + page.value);
  if (page.value === "schema") {
    schema.value = await api(path() + "/schema");
    relations.value = await api(path() + "/relationships");
  }
  if (page.value === "mcp") {
    tools.value = await api(path() + "/mcp/tools");
    tool.value = tools.value[0]?.name ?? "";
  }
  if (page.value === "usage") {
    const rows = await api<{ at: string; provider: string; tokens: number }[]>(
      path() + "/usage",
    );
    usage.value = {
      columns: ["Date", "Provider", "Tokens"],
      rows: rows.map((r) => [r.at, r.provider, r.tokens]),
    };
  }
}
function nav(id: string) {
  if (busy.value) return;
  menu.value = false;
  void router.push("/" + id);
}
watch(page, () => operation(load));
onMounted(() => {
  void operation(load);
  // Provider status is informational: loading it must not hold the busy flag, or early navigation clicks are dropped.
  api<{ providers: { provider: string }[] }>("/status")
    .then((s) => (providers.value = s.providers.map((p) => p.provider)))
    .catch(() => undefined);
});
async function login() {
  if (register.value)
    await api("/auth/register", {
      email: email.value,
      password: password.value,
    });
  const session = await api<{ accessToken: string }>("/auth/login", {
    email: email.value,
    password: password.value,
  });
  setToken(session.accessToken);
  password.value = "";
  workspaces.value = await api("/workspaces/");
  if (!workspaces.value.length)
    workspaces.value = [
      await api("/workspaces/", { name: "Commerce workspace" }),
    ];
  isAdmin.value = (await api<{ admin: boolean }>("/me")).admin;
  const remembered = localStorage.getItem("qm-workspace");
  wid.value =
    workspaces.value.find((w) => w.id === remembered)?.id ??
    workspaces.value[0]!.id;
  sql.value = starterSql();
  signed.value = true;
  auth.value = false;
  await load();
}
function logout() {
  approval.value = undefined;
  approvalOutput.value = "";
  isAdmin.value = false;
  thread.value = undefined;
  timeline.value = [];
  setToken("");
  signed.value = false;
  wid.value = "";
  workspaces.value = [];
  assets.value = [];
  result.value = undefined;
  answer.value = "";
  sql.value = "SELECT * FROM commerce.orders LIMIT 25";
  nav("overview");
}
async function changeWorkspace() {
  approval.value = undefined;
  approvalOutput.value = "";
  thread.value = undefined;
  timeline.value = [];
  result.value = undefined;
  answer.value = "";
  citations.value = [];
  dbSummary.value = undefined;
  sql.value = starterSql();
  await load();
}
async function selectWorkspace(id: string) {
  wid.value = id;
  await changeWorkspace();
}
// A newly connected database gets its own workspace, which becomes the selected one.
async function databaseConnected(w: Workspace) {
  workspaces.value.push(w);
  await selectWorkspace(w.id);
  notice.value =
    locale.value === "tr"
      ? w.name + " bağlandı. Bütün ekranlar artık bu veritabanını kullanıyor."
      : w.name + " is connected. Every screen now uses this database.";
}
async function submitDialog() {
  if (dialog.value === "workspace") {
    const w = await api<Workspace>("/workspaces/", { name: newName.value });
    workspaces.value.push(w);
    wid.value = w.id;
    await changeWorkspace();
  } else {
    await api(path() + "/assets/" + dialog.value, {
      title: title.value,
      body: dialog.value === "knowledge" ? body.value : sql.value,
    });
    await load();
  }
  dialog.value = "";
  notice.value = t("saved");
}
function showDialog(kind: string) {
  title.value = "";
  body.value = "";
  newName.value = "";
  dialog.value = kind;
}
async function run() {
  try {
    result.value = await api(path() + "/query", { sql: sql.value });
    if (result.value?.truncated) notice.value = t("truncated");
  } catch (e) {
    // The server ran nothing: it detected a change and created an approval for the dialog.
    if (e instanceof ApiError && e.message === "write_approval_required") {
      writeApproval.value = {
        id: String(e.problem.approvalId),
        sql: String(e.problem.sql),
      };
      return;
    }
    throw e;
  }
}
async function confirmWrite() {
  const pending = writeApproval.value;
  if (!pending) return;
  writeApproval.value = undefined;
  const response = await api<Dataset>(
    path() + "/approvals/" + pending.id + "/confirm",
    {},
  );
  result.value = response;
  approvalOutput.value = JSON.stringify(response, null, 2);
  notice.value = t("writeDone", { n: response.affectedRows ?? 0 });
}
async function cancelWrite() {
  const pending = writeApproval.value;
  if (!pending) return;
  writeApproval.value = undefined;
  await api(path() + "/approvals/" + pending.id + "/cancel", {});
  notice.value = t("writeCancelled");
}
function download(format: string) {
  if (!result.value) return;
  const url = URL.createObjectURL(
    new Blob([
      format === "csv"
        ? csv(result.value)
        : JSON.stringify(result.value, null, 2),
    ]),
  );
  const a = document.createElement("a");
  a.href = url;
  a.download = "querymind." + format;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
async function ask() {
  approval.value = undefined;
  approvalOutput.value = "";
  timeline.value = [];
  runEnded.value = undefined;
  runStatus.value = "running";
  answerSql.value = "";
  answer.value = "";
  citations.value = [];
  try {
    await agentStream(
      path() + "/ask/stream",
      { text: question.value, conversationId: thread.value },
      (kind, data) => {
        if (kind === "error")
          throw Error(String(data?.code ?? "request_failed"));
        if (kind === "state")
          timeline.value.push({
            state: String(data.State ?? data.state),
            detail: data.Detail == null ? undefined : String(data.Detail),
            at: performance.now(),
          });
        if (kind === "result") {
          answer.value = String(data.answer);
          const approvalId =
            typeof data.approvalId === "string" ? data.approvalId : undefined;
          // Data-changing SQL from the assistant is confirmed in the same dialog as the SQL editor.
          if (approvalId && data.approvalOperation === "write")
            writeApproval.value = { id: approvalId, sql: String(data.sql) };
          else approval.value = approvalId;
          thread.value = String(data.conversationId);
          citations.value = (data.citations as { title: string }[]).map(
            (x) => x.title,
          );
          if (typeof data.sql === "string")
            sql.value = answerSql.value = data.sql;
          runEnded.value = performance.now();
          runStatus.value = "done";
        }
      },
    );
  } catch (e) {
    runEnded.value = performance.now();
    runStatus.value = "failed";
    throw e;
  }
}
// Splits `code` spans out of the answer so they render as code without HTML injection.
function answerParts(text: string) {
  return text
    .split(/(`[^`\n]+`)/)
    .map((part) =>
      part.length > 2 && part.startsWith("`") && part.endsWith("`")
        ? { code: true, text: part.slice(1, -1) }
        : { code: false, text: part },
    );
}
async function copySql() {
  await navigator.clipboard.writeText(answerSql.value);
  copied.value = true;
  setTimeout(() => (copied.value = false), 1500);
}
async function confirmAction() {
  if (!approval.value) return;
  const response = await api(
    path() + "/approvals/" + approval.value + "/confirm",
    {},
  );
  approval.value = undefined;
  approvalOutput.value = JSON.stringify(response, null, 2);
}
function importFile(event: Event) {
  const file = (event.target as HTMLInputElement).files?.[0];
  if (!file) return;
  void operation(async () => {
    if (file.size > 48000) throw Error("File too large");
    body.value = await file.text();
    if (!title.value) title.value = file.name;
  });
}
function selectTool() {
  args.value =
    tool.value === "calculate_percentage_change"
      ? '{"previous":100,"current":120}'
      : "{}";
  output.value = "";
}
watch(tool, selectTool);
</script>
<template>
  <div class="shell">
    <aside
      ref="navigation"
      id="workspace-navigation"
      :class="{ visible: menu }"
      @keydown.esc="menu && toggleMenu()"
    >
      <RouterLink class="brand" to="/welcome"
        ><span class="mark"><Layers :size="23" /></span>QueryMind</RouterLink
      >
      <nav
        v-for="group in groups"
        :key="group.title"
        :aria-label="t(group.title)"
      >
        <small>{{ t(group.title) }}</small><button
          v-for="[id, icon] in group.items"
          :key="id"
          :class="{ active: page === id }"
          :aria-current="page === id ? 'page' : undefined"
          @click="nav(id)"
        >
          <component :is="icon" :size="17" />{{ t(id) }}
        </button>
      </nav>
      <div class="asideFoot"><ShieldCheck :size="18" />{{ t("free") }}</div>
    </aside>
    <div
      v-if="menu"
      class="menu-shade"
      aria-hidden="true"
      @click="toggleMenu"
    ></div>
    <main>
      <header>
        <div class="crumb">
          <button
            ref="menuToggle"
            class="mobile icon"
            @click="toggleMenu"
            :aria-expanded="menu"
            aria-controls="workspace-navigation"
            :aria-label="locale === 'tr' ? 'Menü' : 'Menu'"
          >
            <Menu /></button
          ><PanelLeft :size="16" /><span>{{ t("workspace") }}</span
          ><ChevronRight :size="14" /><strong>{{ t(page) }}</strong>
        </div>
        <div class="actions">
          <button
            class="icon"
            :aria-label="t('lang')"
            @click="locale = locale === 'en' ? 'tr' : 'en'"
          >
            <Globe :size="16" />{{ locale.toUpperCase() }}</button
          ><button class="icon" :aria-label="t('theme')" @click="dark = !dark">
            <component :is="dark ? Sun : Moon" :size="17" /></button
          ><button v-if="!signed" class="outline" @click="auth = true">
            {{ t("sign") }} <LogIn :size="14" /></button
          ><button v-else class="outline" @click="logout">
            {{ t("logout") }}
          </button>
        </div>
      </header>
      <section class="content">
        <div
          class="heading"
          :class="{ 'overview-banner': page === 'overview' }"
        >
          <div
            v-if="page === 'overview'"
            class="contours"
            aria-hidden="true"
          ></div>
          <div class="heading-main">
            <span
              v-if="page !== 'overview'"
              class="page-icon"
              aria-hidden="true"
              ><component :is="pageIcon" :size="22"
            /></span>
            <div>
              <div class="context">
                <span class="dot"></span
                >{{
                  signed && current?.database
                    ? current.database.name
                    : t("demo")
                }}
                <span>/</span> PostgreSQL{{
                  signed && current?.database
                    ? " · " + current.database.schema
                    : ""
                }}
              </div>
              <h1>{{ page === "overview" ? t("title") : t(page) }}</h1>
              <p v-if="page === 'overview'">
                {{
                  signed && connected
                    ? locale === "tr"
                      ? current!.database!.database +
                        " veritabanının tabloları, boyutu ve yapısı."
                      : "Tables, size and structure of " +
                        current!.database!.database +
                        "."
                    : t("description")
                }}
              </p>
              <p v-else-if="te('sub_' + page)" class="page-sub">
                {{ t("sub_" + page) }}
              </p>
            </div>
          </div>
          <div
            v-if="page === 'overview' && !(signed && connected)"
            class="period"
          >
            <CalendarDays :size="16" />{{ t("period") }}
          </div>
        </div>
        <div v-if="signed" class="workspacebar flex-wrap">
          <span class="workspace-label"
            ><Database :size="15" aria-hidden="true" />{{
              locale === "tr" ? "Veritabanı" : "Database"
            }}</span
          ><select
            aria-label="Workspace"
            v-model="wid"
            @change="operation(changeWorkspace)"
          >
            <option v-for="w in workspaces" :key="w.id" :value="w.id">
              {{
                w.name +
                " · " +
                (w.database
                  ? w.database.database + "/" + w.database.schema
                  : "Demo")
              }}
            </option></select
          ><span
            class="source-badge"
            :class="{ demo: !connected }"
            :title="
              current?.database
                ? current.database.host + ':' + current.database.port
                : t('demo')
            "
            >{{
              connected ? (locale === "tr" ? "Bağlı" : "Connected") : "Demo"
            }}</span
          ><button class="ghost" @click="nav('databases')">
            <Plug :size="15" />{{
              locale === "tr" ? "Veritabanı bağla" : "Connect database"
            }}</button
          ><button class="ghost" @click="showDialog('workspace')">
            <Plus :size="15" />{{ t("create") }}
          </button>
        </div>
        <div v-if="error" role="alert" class="banner error">
          <TriangleAlert :size="17" aria-hidden="true" /><span>{{
            error
          }}</span>
          <button @click="operation(load)">{{ t("try") }}</button>
        </div>
        <div v-if="notice" role="status" class="banner info">
          <Info :size="17" aria-hidden="true" /><span>{{ notice }}</span>
        </div>
        <div v-if="busy" role="status" class="banner loading">
          <LoaderCircle :size="16" class="spin" aria-hidden="true" /><span>{{
            t("loading")
          }}</span>
        </div>
        <DatabaseOverview
          v-if="page === 'overview' && signed && connected && dbSummary"
          :data="dbSummary"
          :locale="locale"
        />
        <template
          v-else-if="page === 'overview' && !(signed && connected) && overview"
        >
          <div class="metrics">
            <article
              v-for="(label, i) in ['revenue', 'orders', 'average', 'refunds']"
              :key="label"
            >
              <span class="metricIcon"
                ><component :is="metricIcons[i]" :size="17"
              /></span>
              <div class="metric-label">{{ t(label) }}</div>
              <strong>{{
                i === 1
                  ? Number(overview.totals.rows[0]?.[i]).toLocaleString(locale)
                  : cash(Number(overview.totals.rows[0]?.[i]))
              }}</strong>
            </article>
          </div>
          <div class="charts">
            <article>
              <div class="cardhead">
                <h2>{{ t("trend") }}</h2>
                <div class="switch">
                  <button
                    :class="{ selected: !bar }"
                    :aria-pressed="!bar"
                    @click="bar = false"
                  >
                    {{ t("line") }}</button><button
                    :class="{ selected: bar }"
                    :aria-pressed="bar"
                    @click="bar = true"
                  >
                    {{ t("bar") }}
                  </button>
                </div>
              </div>
              <Trend :data="overview.monthly" :bar="bar" :locale="locale" />
            </article>
            <article>
              <div class="cardhead">
                <h2>{{ t("location") }}</h2>
                <MapPin :size="18" aria-hidden="true" />
              </div>
              <div
                v-for="(row, i) in overview.cities.rows"
                :key="i"
                class="city"
              >
                <div>
                  <span>{{ row[0] }}</span><b>{{ cash(Number(row[1])) }}</b>
                </div>
                <div class="rail">
                  <i
                    :style="{
                      width:
                        (100 * Number(row[1])) /
                          Number(overview.cities.rows[0]?.[1]) +
                        '%',
                      opacity: 1 - i * 0.1,
                    }"
                  ></i>
                </div>
              </div>
            </article>
          </div>
          <article>
            <div class="cardhead">
              <h2>{{ t("recent") }}</h2>
              <button class="textbtn" @click="nav('sql')">
                {{ t("open") }} <ArrowUpRight :size="15" />
              </button>
            </div>
            <DataGrid :data="overview.recent" :locale="locale" /></article
        ></template>
        <article v-else-if="page !== 'overview' && !signed" class="locked">
          <ShieldCheck />
          <h2>{{ t("lock") }}</h2>
          <p v-if="te('sub_' + page)">{{ t("sub_" + page) }}</p>
          <button class="primary" @click="auth = true">
            <LogIn :size="15" />{{ t("sign") }}
          </button>
        </article>
        <template v-else-if="signed && page === 'sql'"
          ><article>
            <div class="cardhead">
              <div class="card-title">
                <span class="card-icon"><Terminal :size="17" /></span>
                <div>
                  <h2>PostgreSQL</h2>
                  <small><ShieldCheck :size="13" />{{ t("security") }}</small>
                </div>
              </div>
              <select
                v-if="templates.length"
                class="template-select"
                aria-label="SQL templates"
                @change="sql = ($event.target as HTMLSelectElement).value"
              >
                <option disabled selected>SQL templates</option>
                <option v-for="q in templates" :key="q" :value="q">
                  {{ q.slice(0, 80) }}
                </option>
              </select>
            </div>
            <SqlEditor v-model="sql" :dark="dark" />
            <div class="actions toolbar">
              <button class="primary" @click="operation(run)">
                <Play :size="14" />{{ t("run") }}</button
              ><button
                @click="
                  operation(async () => {
                    result = await api(path() + '/explain', { sql });
                  })
                "
              >
                <Gauge :size="14" />EXPLAIN</button
              ><span class="toolbar-gap"></span
              ><button @click="showDialog('query')">
                <Bookmark :size="14" />{{ t("save") }}</button
              ><button @click="showDialog('report')">
                <FileText :size="14" />{{ t("saveReport") }}
              </button>
            </div>
          </article>
          <article v-if="result">
            <div class="cardhead">
              <div class="card-title">
                <span class="card-icon"><Table2 :size="17" /></span>
                <div>
                  <h2>
                    {{ t("result") }} · {{ result.rows.length
                    }}{{ result.truncated ? "+" : "" }}
                  </h2>
                  <small v-if="result.columns.length"
                    >{{ result.columns.length }}
                    {{ locale === "tr" ? "kolon" : "columns" }}</small
                  >
                </div>
              </div>
              <div class="actions">
                <button @click="download('csv')">
                  <Download :size="14" />CSV</button
                ><button @click="download('json')">
                  <Download :size="14" />JSON
                </button>
              </div>
            </div>
            <ResultView :data="result" /></article
        ></template>
        <Connections
          v-else-if="page === 'databases' && wid"
          :key="wid"
          :wid="wid"
          :workspaces="workspaces"
          @select="(id) => operation(() => selectWorkspace(id))"
          @connected="(w) => operation(() => databaseConnected(w))"
        /><WorkspaceSettings
          @renamed="
            (name) => {
              const w = workspaces.find((x) => x.id === wid);
              if (w) w.name = name;
            }
          "
          v-else-if="page === 'settings' && wid"
          :key="wid"
          :wid="wid"
        /><Boards
          v-else-if="page === 'dashboards' && wid"
          :key="wid"
          :wid="wid"
        />
        <template v-else-if="page === 'schema'">
          <article>
            <div class="cardhead">
              <div class="card-title">
                <span class="card-icon"><Database :size="17" /></span>
                <div>
                  <h2>{{ current?.database?.schema ?? "commerce" }}</h2>
                  <small
                    >{{ names.length }}
                    {{ locale === "tr" ? "tablo" : "tables" }}</small
                  >
                </div>
              </div>
              <label class="search-field"
                ><Search :size="15" aria-hidden="true" /><input
                  v-model="search"
                  :placeholder="t('search')"
                  :aria-label="t('search')"
              /></label>
            </div>
            <div v-if="!names.length" class="empty">
              <Inbox :size="26" /><span>{{ t("empty") }}</span>
            </div>
            <div class="schema-grid">
              <details v-for="table in names" :key="table" class="schema-table">
                <summary>
                  <Table2 :size="15" aria-hidden="true" /><span
                    class="schema-name"
                    >{{ table }}</span
                  ><span class="count-chip">{{ columnsOf(table).length }}</span>
                </summary>
                <ul class="column-list">
                  <li v-for="c in columnsOf(table)" :key="c.name">
                    <code>{{ c.name }}</code><span class="type-chip">{{
                      c.type
                    }}</span>
                  </li>
                </ul>
              </details>
            </div>
          </article>
          <article v-if="relations">
            <div class="cardhead">
              <div class="card-title">
                <span class="card-icon"><Waypoints :size="17" /></span>
                <h2>{{ locale === "tr" ? "İlişkiler" : "Foreign keys" }}</h2>
              </div>
            </div>
            <DataGrid :data="relations" :locale="locale" />
          </article>
        </template>
        <article
          v-else-if="['query', 'report', 'history', 'knowledge'].includes(page)"
        >
          <div class="cardhead">
            <div class="card-title">
              <span class="card-icon"
                ><component :is="pageIcon" :size="17"
              /></span>
              <h2>{{ t(page) }}</h2>
              <span v-if="assets.length" class="count-chip">{{
                assets.length
              }}</span>
            </div>
            <button
              v-if="page === 'knowledge'"
              @click="showDialog('knowledge')"
            >
              <FileUp :size="14" />{{ t("import") }}
            </button>
          </div>
          <div v-if="!assets.length" class="empty">
            <Inbox :size="26" /><span>{{ t("empty") }}</span>
          </div>
          <div class="asset-list">
            <details v-for="a in assets" :key="a.id" class="asset">
              <summary>
                <span class="asset-title"
                  >{{ a.title
                  }}<code v-if="page !== 'knowledge'" class="asset-preview">{{
                    a.body.replace(/\s+/g, " ").slice(0, 140)
                  }}</code></span
                ><span class="asset-date"
                  ><Clock :size="13" aria-hidden="true" />{{
                    new Date(a.createdAt).toLocaleDateString(locale)
                  }}</span
                >
              </summary>
              <pre>{{ a.body }}</pre>
              <div v-if="page !== 'knowledge'" class="actions">
                <button
                  class="primary"
                  @click="
                    sql = a.body;
                    nav('sql');
                  "
                >
                  <Code2 :size="14" />{{ t("open") }}
                </button>
              </div>
            </details>
          </div>
        </article>
        <article v-else-if="page === 'assistant'">
          <div class="composer">
            <textarea
              v-model="question"
              :placeholder="t('ask')"
              :aria-label="t('ask')"
              @keydown.ctrl.enter.prevent="operation(ask)"
              @keydown.meta.enter.prevent="operation(ask)"
            />
            <div class="composer-bar">
              <div class="provider-chips">
                <span v-for="p in providers" :key="p" class="chip"
                  ><Sparkles :size="12" />{{
                    p.charAt(0) + p.slice(1).toLowerCase()
                  }}</span
                ><span v-if="!providers.length" class="composer-hint">{{
                  t("manual")
                }}</span>
              </div>
              <kbd class="composer-hint">Ctrl + Enter</kbd>
              <button class="primary" @click="operation(ask)">
                <Send :size="14" />{{ t("ask") }}
              </button>
            </div>
          </div>
          <AgentRun
            v-if="timeline.length"
            :steps="timeline"
            :status="runStatus"
            :ended-at="runEnded"
            :locale="locale"
          />
          <div v-if="answer" class="answer-card">
            <p class="answer-text">
              <template v-for="(part, i) in answerParts(answer)" :key="i"
                ><code v-if="part.code">{{ part.text }}</code
                ><template v-else>{{ part.text }}</template></template
              >
            </p>
            <div v-if="answerSql && !approval" class="answer-sql">
              <div class="answer-sql-head">
                <span>SQL</span>
                <button type="button" @click="operation(copySql)">
                  {{
                    copied
                      ? locale === "tr"
                        ? "Kopyalandı"
                        : "Copied"
                      : locale === "tr"
                        ? "Kopyala"
                        : "Copy"
                  }}
                </button>
              </div>
              <pre>{{ answerSql }}</pre>
            </div>
          </div>
          <div v-if="approval" class="approval-card">
            <div class="approval-head">
              <ShieldCheck :size="16" />{{
                locale === "tr"
                  ? "Bu işlem onayınızı bekliyor"
                  : "This action needs your confirmation"
              }}
            </div>
            <pre>{{ sql }}</pre>
            <div class="actions">
              <button class="primary" @click="operation(confirmAction)">
                {{
                  locale === "tr" ? "Onayla" : "Confirm action"
                }}</button><button @click="approval = undefined">
                {{ t("cancel") }}
              </button>
            </div>
          </div>
          <pre v-if="approvalOutput">{{ approvalOutput }}</pre>
          <div v-if="answer" class="answer-actions">
            <p v-if="citations.length">
              {{ t("sources") }} · {{ citations.join(", ") }}
            </p>
            <button class="primary" @click="nav('sql')">{{ t("open") }}</button>
          </div>
        </article>
        <article v-else-if="page === 'mcp'">
          <div class="cardhead">
            <div class="card-title">
              <span class="card-icon"><Waypoints :size="17" /></span>
              <div>
                <h2>Analytics Utility</h2>
                <small
                  >{{ tools.length }}
                  {{ locale === "tr" ? "araç" : "tools" }}</small
                >
              </div>
            </div>
          </div>
          <div class="mcp-grid">
            <div class="mcp-pane">
              <label
                >{{ t("tools")
                }}<select v-model="tool">
                  <option v-for="x in tools" :key="x.name">{{ x.name }}</option>
                </select></label
              >
              <div class="code-label"><Braces :size="13" />JSON Schema</div>
              <pre>{{
                JSON.stringify(
                  tools.find((x) => x.name === tool)?.jsonSchema,
                  null,
                  2,
                )
              }}</pre>
            </div>
            <div class="mcp-pane">
              <label
                >{{ t("args") }}<textarea v-model="args" class="code" /></label
              ><button
                class="primary"
                @click="
                  operation(async () => {
                    output = JSON.stringify(
                      await api(
                        path() + '/mcp/tools/' + tool,
                        JSON.parse(args),
                      ),
                      null,
                      2,
                    );
                  })
                "
              >
                <Play :size="14" />MCP
              </button>
              <template v-if="output">
                <div class="code-label"><Terminal :size="13" />Output</div>
                <pre>{{ output }}</pre>
              </template>
            </div>
          </div>
        </article>
        <article v-else-if="page === 'usage' && usage">
          <div class="cardhead">
            <div class="card-title">
              <span class="card-icon"><Activity :size="17" /></span>
              <h2>{{ t("usage") }}</h2>
              <span v-if="usage.rows.length" class="count-chip">{{
                usage.rows.length
              }}</span>
            </div>
          </div>
          <DataGrid v-if="usage.rows.length" :data="usage" :locale="locale" />
          <div v-else class="empty">
            <Inbox :size="26" /><span>{{ t("empty") }}</span>
          </div>
        </article>
        <RetrievalPanel
          v-if="signed && page === 'knowledge'"
          :key="wid"
          :wid="wid"
        /><AdminPanel v-if="isAdmin && page === 'settings'" />
      </section>
    </main>
  </div>
  <Dialog
    :open="Boolean(auth || dialog)"
    @update:open="
      (open) => {
        if (!open) {
          auth = false;
          dialog = '';
          error = '';
        }
      }
    "
    ><DialogPortal
      ><DialogOverlay class="dialog-overlay" /><DialogContent
        as-child
        :aria-describedby="undefined"
      >
        <form
          class="dialog-form"
          @submit.prevent="operation(auth ? login : submitDialog)"
        >
          <span v-if="auth" class="dialog-mark" aria-hidden="true"
            ><Layers :size="20"
          /></span>
          <DialogTitle as="h2">
            {{
              auth
                ? t(register ? "register" : "sign")
                : t(
                    dialog === "workspace"
                      ? "create"
                      : dialog === "knowledge"
                        ? "import"
                        : dialog === "report"
                          ? "saveReport"
                          : "save",
                  )
            }}
          </DialogTitle>
          <template v-if="auth"
            ><label
              >{{ t("email")
              }}<input
                required
                type="email"
                v-model="email"
                autocomplete="username" /></label
            ><label
              >{{ t("password")
              }}<input
                required
                type="password"
                v-model="password"
                :autocomplete="
                  register ? 'new-password' : 'current-password'
                " /></label></template
          ><label v-else-if="dialog === 'workspace'"
            >{{ t("name")
            }}<input required maxlength="80" v-model="newName" /></label
          ><template v-else
            ><label
              >{{ t("name")
              }}<input required v-model="title" maxlength="120" /></label
            ><label v-if="dialog === 'knowledge'"
              >{{ t("body")
              }}<input
                type="file"
                accept=".md,.txt,text/plain,text/markdown"
                @change="importFile"
              /><textarea required v-model="body" maxlength="12000" /></label
          ></template>
          <p role="alert" v-if="error">{{ error }}</p>
          <div class="actions">
            <button class="primary" :disabled="busy">
              {{
                auth
                  ? t(register ? "register" : "sign")
                  : t(
                      dialog === "report"
                        ? "saveReport"
                        : dialog === "workspace"
                          ? "create"
                          : dialog === "knowledge"
                            ? "import"
                            : "save",
                    )
              }}</button><button
              type="button"
              @click="
                auth = false;
                dialog = '';
                error = '';
              "
            >
              {{ t("cancel") }}
            </button>
          </div>
          <button
            v-if="auth"
            class="textbtn"
            type="button"
            @click="register = !register"
          >
            {{ t(register ? "sign" : "register") }}
          </button>
        </form></DialogContent
      ></DialogPortal
    ></Dialog
  >
  <Dialog
    :open="Boolean(writeApproval)"
    @update:open="(open) => !open && operation(cancelWrite)"
    ><DialogPortal
      ><DialogOverlay class="dialog-overlay" /><DialogContent
        as-child
        role="alertdialog"
        :aria-describedby="'write-warning'"
      >
        <div class="dialog-form write-approval">
          <DialogTitle as="h2">{{ t("writeTitle") }}</DialogTitle>
          <p id="write-warning" class="alert">{{ t("writeWarning") }}</p>
          <pre>{{ writeApproval?.sql }}</pre>
          <div class="actions">
            <button
              class="danger"
              :disabled="busy"
              @click="operation(confirmWrite)"
            >
              {{ t("writeConfirm") }}</button><button
              type="button"
              :disabled="busy"
              @click="operation(cancelWrite)"
            >
              {{ t("cancel") }}
            </button>
          </div>
        </div></DialogContent
      ></DialogPortal
    ></Dialog
  >
</template>
