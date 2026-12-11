<script setup lang="ts">
import { computed, defineAsyncComponent, ref, watch } from "vue";
import { useI18n } from "vue-i18n";
import type { Dataset } from "../api";
import DataGrid from "./DataGrid.vue";
import { chartTypes, type ChartType } from "../charts";
const Chart = defineAsyncComponent(() => import("./ResultChart.vue"));
const props = defineProps<{ data: Dataset }>(),
  { t, locale } = useI18n();
const choices = computed(() => chartTypes(props.data)),
  type = ref<ChartType>("table");
watch(
  () => props.data,
  () => {
    type.value = choices.value.includes("line") ? "line" : "table";
  },
  { immediate: true },
);
</script>
<template>
  <div>
    <label class="chartChoice"
      >{{ locale === "tr" ? "Görünüm" : "View"
      }}<select v-model="type">
        <option v-for="c in choices" :key="c" :value="c">
          {{ t("chart_" + c) }}
        </option>
      </select></label
    ><DataGrid v-if="type === 'table'" :data="data" :locale="locale" /><strong
      v-else-if="type === 'kpi'"
      class="kpi-number"
      >{{
        Number(data.rows[0]?.find((v) => typeof v === "number")).toLocaleString(
          locale,
        )
      }}</strong
    ><Chart v-else :data="data" :type="type" />
  </div>
</template>
<style scoped>
.chartChoice {
  margin: 10px 0;
  display: flex;
  align-items: center;
  gap: 10px;
}
.kpi-number {
  font-size: 32px;
}
</style>
