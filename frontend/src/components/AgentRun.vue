<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch, type Component } from "vue";
import {
  BrainCircuit,
  Check,
  ChevronDown,
  CircleAlert,
  CircleCheck,
  DatabaseZap,
  Library,
  LoaderCircle,
  MessageSquareText,
  ShieldCheck,
  Sparkles,
  Wrench,
  Zap,
} from "@lucide/vue";

export interface AgentStep {
  state: string;
  detail?: string;
  at: number;
}
const props = defineProps<{
  steps: AgentStep[];
  status: "running" | "done" | "failed";
  endedAt?: number;
  locale: string;
}>();

const tr = computed(() => props.locale === "tr");
const open = ref(true);
const now = ref(performance.now());
let timer: ReturnType<typeof setInterval> | undefined;
watch(
  () => props.status,
  (status) => {
    clearInterval(timer);
    if (status === "running") {
      open.value = true;
      timer = setInterval(() => (now.value = performance.now()), 100);
    }
  },
  { immediate: true },
);
onBeforeUnmount(() => clearInterval(timer));

const tools: Record<string, [string, string]> = {
  get_schema: ["Şemayı okudu", "Read the schema"],
  list_database_tables: ["Tabloları listeledi", "Listed tables"],
  get_table_details: ["Tablo ayrıntılarına baktı", "Inspected a table"],
  get_table_relationships: [
    "Tablo ilişkilerine baktı",
    "Checked relationships",
  ],
  search_schema_knowledge: ["Şema bilgisinde aradı", "Searched schema notes"],
  search_business_rules: ["İş kurallarında aradı", "Searched business rules"],
  get_definitions: ["Tanımlara baktı", "Looked up definitions"],
  list_sql_templates: ["SQL şablonlarına baktı", "Checked SQL templates"],
  validate_sql: ["SQL'i denedi", "Tested the SQL"],
  explain_query: ["Sorgu planını inceledi", "Explained the query plan"],
  execute_sql: ["Sorguyu çalıştırdı", "Ran a query"],
  save_query: ["Sorguyu kaydetmek istedi", "Asked to save the query"],
  create_report: ["Rapor oluşturmak istedi", "Asked to create a report"],
  calculate_statistics: ["İstatistik hesapladı", "Calculated statistics"],
  calculate_percentage_change: [
    "Yüzde değişim hesapladı",
    "Calculated a change",
  ],
  get_query_history: ["Sorgu geçmişine baktı", "Read query history"],
};
const providers: Record<string, string> = { GEMINI: "Gemini", GROQ: "Groq" };

interface Row {
  icon: Component;
  title: string;
  note?: string;
  chip?: string;
  tone: "info" | "model" | "tool" | "ok" | "fail";
  start: number;
  end?: number;
}
const rows = computed<Row[]>(() => {
  const L = (t: string, e: string) => (tr.value ? t : e);
  let thought = 0;
  const list = props.steps.map((s, i): Row => {
    const start = s.at,
      end = props.steps[i + 1]?.at ?? props.endedAt;
    const base = { start, end };
    switch (s.state) {
      case "started":
        return {
          ...base,
          icon: MessageSquareText,
          tone: "info",
          title: L("Soru alındı", "Question received"),
        };
      case "knowledge_retrieved":
        return {
          ...base,
          icon: Library,
          tone: "info",
          title: L(
            "Şema, örnekler ve değerler toplandı",
            "Gathered schema, examples and values",
          ),
          chip:
            s.detail === "hybrid"
              ? L("Anlamsal + metin", "Semantic + text")
              : L("Metin araması", "Text search"),
        };
      case "cache_hit":
        return {
          ...base,
          icon: Zap,
          tone: "ok",
          title: L("Önbellekten yanıtlandı", "Answered from cache"),
          chip: providers[s.detail ?? ""] ?? s.detail,
        };
      case "model_requested":
        thought++;
        return {
          ...base,
          icon: BrainCircuit,
          tone: "model",
          title:
            thought === 1
              ? L("Model soruyu düşünüyor", "Model is thinking")
              : L("Model sonucu değerlendiriyor", "Model reviews the result"),
          chip: providers[s.detail ?? ""] ?? s.detail,
        };
      case "tool_completed": {
        const name = s.detail ?? "";
        const label = tools[name];
        return {
          ...base,
          icon: Wrench,
          tone: "tool",
          title: label ? L(label[0], label[1]) : name.replaceAll("_", " "),
          note: name,
        };
      }
      case "sql_validated":
        return {
          ...base,
          icon: ShieldCheck,
          tone: "ok",
          title: L(
            "SQL veritabanında doğrulandı",
            "SQL checked against the database",
          ),
        };
      default:
        return {
          ...base,
          icon: DatabaseZap,
          tone: "info",
          title: (s.detail ?? s.state).replaceAll("_", " "),
        };
    }
  });
  if (props.status === "done" && props.endedAt)
    list.push({
      icon: CircleCheck,
      tone: "ok",
      title: L("Yanıt hazır", "Answer ready"),
      start: props.endedAt,
      end: props.endedAt,
    });
  if (props.status === "failed" && props.endedAt)
    list.push({
      icon: CircleAlert,
      tone: "fail",
      title: L("Yanıt alınamadı", "No answer"),
      start: props.endedAt,
      end: props.endedAt,
    });
  return list;
});

const total = computed(() => {
  const first = props.steps[0]?.at;
  if (first === undefined) return 0;
  return (props.endedAt ?? now.value) - first;
});
const seconds = (ms: number) =>
  new Intl.NumberFormat(props.locale, {
    maximumFractionDigits: ms < 10000 ? 1 : 0,
    minimumFractionDigits: ms < 10000 ? 1 : 0,
  }).format(ms / 1000) + (tr.value ? " sn" : " s");
const duration = (row: Row, last: boolean) => {
  const end =
    row.end ?? (last && props.status === "running" ? now.value : undefined);
  if (end === undefined || end - row.start < 50) return "";
  return seconds(end - row.start);
};
const stepCount = computed(() => props.steps.length);
</script>

<template>
  <section class="agent-run" :class="status" :aria-busy="status === 'running'">
    <button
      type="button"
      class="agent-run-head"
      :aria-expanded="open"
      @click="open = !open"
    >
      <span class="agent-run-mark"><Sparkles :size="16" /></span>
      <span class="agent-run-title">
        <strong>{{
          tr ? "Asistanın çalışma adımları" : "How the assistant worked"
        }}</strong>
        <small>
          {{ stepCount }}
          {{ tr ? "adım" : stepCount === 1 ? "step" : "steps" }} ·
          {{ seconds(total) }}
        </small>
      </span>
      <span class="agent-run-status" role="status">
        <template v-if="status === 'running'">
          <LoaderCircle :size="14" class="spin" />{{
            tr ? "Çalışıyor" : "Working"
          }}
        </template>
        <template v-else-if="status === 'done'">
          <Check :size="14" />{{ tr ? "Tamamlandı" : "Done" }}
        </template>
        <template v-else>
          <CircleAlert :size="14" />{{ tr ? "Hata" : "Failed" }}
        </template>
      </span>
      <ChevronDown
        :size="16"
        class="agent-run-chevron"
        :class="{ flipped: open }"
      />
    </button>
    <div
      v-if="status === 'running'"
      class="agent-run-progress"
      aria-hidden="true"
    >
      <span />
    </div>
    <ol v-show="open" class="agent-run-steps">
      <li
        v-for="(row, i) in rows"
        :key="i"
        :class="[
          row.tone,
          { active: status === 'running' && i === rows.length - 1 },
        ]"
      >
        <span class="step-dot">
          <LoaderCircle
            v-if="status === 'running' && i === rows.length - 1"
            :size="14"
            class="spin"
          />
          <component :is="row.icon" v-else :size="14" />
        </span>
        <span class="step-text">
          <span class="step-title">{{ row.title }}</span>
          <code v-if="row.note" class="step-note">{{ row.note }}</code>
          <span v-if="row.chip" class="step-chip">{{ row.chip }}</span>
        </span>
        <span class="step-time">{{
          duration(row, i === rows.length - 1)
        }}</span>
      </li>
    </ol>
  </section>
</template>
