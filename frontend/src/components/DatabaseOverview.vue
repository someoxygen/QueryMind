<script setup lang="ts">
import { computed } from "vue";
import { Table2, Rows3, HardDrive, Server, Database } from "@lucide/vue";
import DataGrid from "./DataGrid.vue";
import type { DatabaseSummary } from "../api";
const props = defineProps<{ data: DatabaseSummary; locale: string }>();
const tr = computed(() => props.locale === "tr");
const number = (n: number) =>
  new Intl.NumberFormat(props.locale, {
    notation: n >= 100000 ? "compact" : "standard",
  }).format(n);
function bytes(n: number) {
  const units = ["B", "KB", "MB", "GB", "TB"];
  let i = 0;
  while (n >= 1024 && i < units.length - 1) {
    n /= 1024;
    i++;
  }
  return (
    new Intl.NumberFormat(props.locale, {
      maximumFractionDigits: n < 10 && i > 0 ? 1 : 0,
    }).format(n) +
    " " +
    units[i]
  );
}
const totalRows = computed(() =>
  props.data.tables.reduce((s, t) => s + t.rows, 0),
);
const largest = computed(() =>
  props.data.tables.filter((t) => t.bytes > 0).slice(0, 8),
);
const grid = computed(() => ({
  columns: tr.value
    ? ["Tablo", "Tür", "Satır (tahmini)", "Kolon", "Boyut"]
    : ["Table", "Kind", "Rows (estimated)", "Columns", "Size"],
  rows: props.data.tables.map((t) => [
    t.name,
    t.kind,
    t.rows,
    t.columns,
    bytes(t.bytes),
  ]),
}));
</script>
<template>
  <div class="metrics">
    <article>
      <span class="metricIcon"><Table2 :size="17" /></span>
      <div class="metric-label">
        {{ tr ? "Tablo ve görünüm" : "Tables and views" }}
      </div>
      <strong>{{ number(data.tables.length) }}</strong>
    </article>
    <article>
      <span class="metricIcon"><Rows3 :size="17" /></span>
      <div class="metric-label">
        {{ tr ? "Toplam satır (tahmini)" : "Rows (estimated)" }}
      </div>
      <strong>{{ number(totalRows) }}</strong>
    </article>
    <article>
      <span class="metricIcon"><HardDrive :size="17" /></span>
      <div class="metric-label">
        {{ tr ? "Veritabanı boyutu" : "Database size" }}
      </div>
      <strong>{{ bytes(data.size) }}</strong>
    </article>
    <article>
      <span class="metricIcon"><Server :size="17" /></span>
      <div class="metric-label">PostgreSQL</div>
      <strong>{{ data.version.split(" ")[0] }}</strong>
    </article>
  </div>
  <div class="charts">
    <article>
      <div class="cardhead">
        <div class="card-title">
          <span class="card-icon"><Database :size="17" /></span>
          <div>
            <h2>{{ data.database }}</h2>
            <small>{{
              (data.host ? data.host + ":" + data.port + " · " : "") +
              (tr ? "şema " : "schema ") +
              data.schema
            }}</small>
          </div>
        </div>
      </div>
      <DataGrid v-if="data.tables.length" :data="grid" :locale="locale" />
      <div v-else class="empty">
        <Table2 :size="26" /><span>{{
          tr
            ? "Bu şemada okunabilir tablo yok."
            : "No readable tables in this schema."
        }}</span>
      </div>
    </article>
    <article>
      <div class="cardhead">
        <h2>{{ tr ? "En büyük tablolar" : "Largest tables" }}</h2>
        <HardDrive :size="18" aria-hidden="true" />
      </div>
      <div v-for="(t, i) in largest" :key="t.name" class="city">
        <div>
          <span>{{ t.name }}</span><b>{{ bytes(t.bytes) }}</b>
        </div>
        <div class="rail">
          <i
            :style="{
              width: (100 * t.bytes) / (largest[0]?.bytes || 1) + '%',
              opacity: 1 - i * 0.08,
            }"
          ></i>
        </div>
      </div>
      <p v-if="!largest.length">
        {{ tr ? "Boyut bilgisi yok." : "No size information." }}
      </p>
    </article>
  </div>
</template>
