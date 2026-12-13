<script setup lang="ts">
import Dialog from "./components/ui/dialog/Dialog.vue";
import {
  DialogPortal,
  DialogOverlay,
  DialogContent,
  DialogTitle,
} from "reka-ui";
import { computed, nextTick, onMounted, ref, watch, defineAsyncComponent } from "vue";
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
} from "@lucide/vue";
import {
  api,
  ApiError,
  setToken,
  csv,
  agentStream,
  type Asset,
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
import ResultView from "./components/ResultView.vue";
import DataGrid from "./components/DataGrid.vue";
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
  timeline = ref<string[]>([]);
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
const isAdmin = ref(false);
const path = () => "/workspaces/" + wid.value;
const names = computed(() =>
  [...new Set(schema.value.map((c) => c.table))].filter((n) =>
    n.includes(search.value.toLowerCase()),
  ),
);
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
    navigation.value?.querySelector<HTMLButtonElement>("button.active")?.focus();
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
      (te(msg) ? t(msg) : msg) + (typeof detail === "string" ? ": " + detail : "");
  } finally {
    busy.value = false;
  }
}
async function load() {
  assets.value = [];
  output.value = "";
  search.value = "";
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
onMounted(() =>
  operation(async () => {
    await load();
    providers.value = (
      await api<{ providers: { provider: string }[] }>("/status")
    ).providers.map((p) => p.provider);
  }),
);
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
  wid.value = workspaces.value[0]!.id;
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
  sql.value = "SELECT * FROM commerce.orders LIMIT 25";
  await load();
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
  answer.value = "";
  citations.value = [];
  await agentStream(
    path() + "/ask/stream",
    { text: question.value, conversationId: thread.value },
    (kind, data) => {
      if (kind === "error") throw Error(String(data?.code ?? "request_failed"));
      if (kind === "state")
        timeline.value.push(String(data.Detail ?? data.State ?? data.state));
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
        if (typeof data.sql === "string") sql.value = data.sql;
      }
    },
  );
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
    <aside ref="navigation" id="workspace-navigation" :class="{ visible: menu }" @keydown.esc="menu && toggleMenu()">
      <RouterLink class="brand" to="/welcome"
        ><span class="mark"><Layers :size="23" /></span>QueryMind</RouterLink
      >
      <nav v-for="group in groups" :key="group.title" :aria-label="t(group.title)">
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
    <div v-if="menu" class="menu-shade" aria-hidden="true" @click="toggleMenu"></div>
    <main>
      <header>
        <div class="crumb">
          <button ref="menuToggle" class="mobile icon" @click="toggleMenu" :aria-expanded="menu" aria-controls="workspace-navigation" :aria-label="locale === 'tr' ? 'Menü' : 'Menu'">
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
        <div class="heading" :class="{ 'overview-banner': page === 'overview' }">
          <div v-if="page === 'overview'" class="contours" aria-hidden="true"></div>
          <div>
            <div class="context">
              <span class="dot"></span>{{ t("demo") }} <span>/</span> PostgreSQL
            </div>
            <h1>{{ page === "overview" ? t("title") : t(page) }}</h1>
            <p v-if="page === 'overview'">{{ t("description") }}</p>
          </div>
          <div v-if="page === 'overview'" class="period">
            <CalendarDays :size="16" />{{ t("period") }}
          </div>
        </div>
        <div v-if="signed" class="workspacebar flex-wrap">
          <select
            aria-label="Workspace"
            v-model="wid"
            @change="operation(changeWorkspace)"
          >
            <option v-for="w in workspaces" :key="w.id" :value="w.id">
              {{ w.name }}
            </option></select
          ><button @click="showDialog('workspace')">+ {{ t("create") }}</button>
        </div>
        <p v-if="error" role="alert" class="alert">
          {{ error }} <button @click="operation(load)">{{ t("try") }}</button>
        </p>
        <p v-if="notice" role="status">{{ notice }}</p>
        <p v-if="busy" role="status">{{ t("loading") }}</p>
        <template v-if="page === 'overview' && overview">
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
                  <button :class="{ selected: !bar }" :aria-pressed="!bar" @click="bar = false">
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
              <div class="cardhead"><h2>{{ t("location") }}</h2><MapPin :size="18" aria-hidden="true" /></div>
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
          <button class="primary" @click="auth = true">{{ t("sign") }}</button>
        </article>
        <template v-else-if="signed && page === 'sql'"
          ><article>
            <div class="cardhead">
              <h2>PostgreSQL</h2>
              <span class="context">{{ t("security") }}</span>
            </div>
            <select
              aria-label="SQL templates"
              @change="sql = ($event.target as HTMLSelectElement).value"
            >
              <option disabled selected>SQL templates</option>
              <option v-for="q in templates" :key="q" :value="q">
                {{ q.slice(0, 80) }}
              </option></select
            ><SqlEditor v-model="sql" :dark="dark" />
            <div class="actions">
              <button class="primary" @click="operation(run)">
                <Play :size="14" />{{ t("run") }}</button
              ><button
                @click="
                  operation(async () => {
                    result = await api(path() + '/explain', { sql });
                  })
                "
              >
                EXPLAIN</button
              ><button @click="showDialog('query')">{{ t("save") }}</button
              ><button @click="showDialog('report')">
                {{ t("saveReport") }}
              </button>
            </div>
          </article>
          <article v-if="result">
            <div class="cardhead">
              <h2>
                {{ t("result") }} · {{ result.rows.length
                }}{{ result.truncated ? "+" : "" }}
              </h2>
              <div>
                <button @click="download('csv')">CSV</button
                ><button @click="download('json')">JSON</button>
              </div>
            </div>
            <ResultView :data="result" /></article
        ></template>
        <Connections
          v-else-if="page === 'databases' && wid"
          :key="wid"
          :wid="wid"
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
        <article v-else-if="page === 'schema'">
          <input v-model="search" :placeholder="t('search')" />
          <details v-for="table in names" :key="table">
            <summary>{{ table }}</summary>
            <p
              v-for="c in schema.filter((x) => x.table === table)"
              :key="c.name"
            >
              <code>{{ c.name }}</code> · {{ c.type }}
            </p>
          </details>
          <details v-if="relations">
            <summary>
              {{ locale === "tr" ? "İlişkiler" : "Foreign keys" }}
            </summary>
            <DataGrid :data="relations" :locale="locale" />
          </details>
        </article>
        <article
          v-else-if="['query', 'report', 'history', 'knowledge'].includes(page)"
        >
          <div class="cardhead">
            <h2>{{ t(page) }}</h2>
            <button
              v-if="page === 'knowledge'"
              @click="showDialog('knowledge')"
            >
              {{ t("import") }}
            </button>
          </div>
          <p v-if="!assets.length">{{ t("empty") }}</p>
          <details v-for="a in assets" :key="a.id">
            <summary>
              {{ a.title }} ·
              {{ new Date(a.createdAt).toLocaleDateString(locale) }}
            </summary>
            <pre>{{ a.body }}</pre>
            <button
              v-if="page !== 'knowledge'"
              @click="
                sql = a.body;
                nav('sql');
              "
            >
              {{ t("open") }}
            </button>
          </details>
        </article>
        <article v-else-if="page === 'assistant'">
          <p>{{ providers.join(", ") || t("manual") }}</p>
          <textarea v-model="question" :placeholder="t('ask')" /><button
            class="primary"
            @click="operation(ask)"
          >
            {{ t("ask") }}
          </button>
          <ol v-if="timeline.length">
            <li v-for="(step, i) in timeline" :key="i">
              {{ step.replaceAll("_", " ") }}
            </li>
          </ol>
          <p v-if="answer">{{ answer }}</p>
          <template v-if="approval">
            <pre>{{ sql }}</pre>
            <button class="primary" @click="operation(confirmAction)">
              {{
                locale === "tr" ? "Onayla" : "Confirm action"
              }}</button><button @click="approval = undefined">
              {{ t("cancel") }}
            </button></template
          >
          <pre v-if="approvalOutput">{{ approvalOutput }}</pre>
          <div v-if="answer">
            <p>{{ t("sources") }} · {{ citations.join(", ") }}</p>
            <button @click="nav('sql')">{{ t("open") }}</button>
          </div>
        </article>
        <article v-else-if="page === 'mcp'">
          <h2>Analytics Utility</h2>
          <label
            >{{ t("tools")
            }}<select v-model="tool">
              <option v-for="x in tools" :key="x.name">{{ x.name }}</option>
            </select></label
          >
          <pre>{{
            JSON.stringify(
              tools.find((x) => x.name === tool)?.jsonSchema,
              null,
              2,
            )
          }}</pre>
          <label>{{ t("args") }}<textarea v-model="args" /></label
          ><button
            class="primary"
            @click="
              operation(async () => {
                output = JSON.stringify(
                  await api(path() + '/mcp/tools/' + tool, JSON.parse(args)),
                  null,
                  2,
                );
              })
            "
          >
            <Play :size="14" />MCP
          </button>
          <pre v-if="output">{{ output }}</pre>
        </article>
        <article v-else-if="page === 'usage' && usage">
          <DataGrid :data="usage" :locale="locale" />
          <p v-if="!usage.rows.length">{{ t("empty") }}</p>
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
            <button class="danger" :disabled="busy" @click="operation(confirmWrite)">
              {{ t("writeConfirm") }}</button
            ><button type="button" :disabled="busy" @click="operation(cancelWrite)">
              {{ t("cancel") }}
            </button>
          </div>
        </div></DialogContent
      ></DialogPortal
    ></Dialog
  >
</template>
