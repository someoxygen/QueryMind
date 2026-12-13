<script setup lang="ts">
import { ref, onMounted, onBeforeUnmount, watch } from "vue";
import * as echarts from "echarts/core";
import { BarChart, LineChart, PieChart, ScatterChart } from "echarts/charts";
import {
  GridComponent,
  TooltipComponent,
} from "echarts/components";
import { CanvasRenderer } from "echarts/renderers";
import type { Dataset } from "../api";
import { usePreferences } from "../preferences";
import { chartTypes, type ChartType } from "../charts";
echarts.use([
  BarChart,
  LineChart,
  PieChart,
  ScatterChart,
  GridComponent,
  TooltipComponent,
  CanvasRenderer,
]);
const props = defineProps<{ data: Dataset; type: ChartType }>(),
  el = ref<HTMLElement>();
const preferences = usePreferences();
let chart: echarts.ECharts | undefined, observer: ResizeObserver | undefined;
function draw() {
  const { data, type } = props;
  if (!chartTypes(data).includes(type)) {
    chart?.clear();
    return;
  }
  const rows = data.rows.slice(0, 100),
    labels = rows.map((r) => String(r[0])),
    values = rows.map((r) => Number(r[1]));
  const base = {
    animation: false,
    color: ["#8776db", "#3da586", "#598bcc", "#d39957", "#be70a5", "#8a9857"],
    textStyle: { color: getComputedStyle(el.value!).getPropertyValue("--muted").trim() },
    tooltip: { renderMode: "richText" },
  };
  if (type === "pie" || type === "donut") {
    chart?.setOption(
      {
        ...base,
        series: [
          {
            type: "pie",
            radius: type === "pie" ? "68%" : ["42%", "68%"],
            data: labels.map((name, i) => ({ name, value: values[i] })),
          },
        ],
      },
      true,
    );
    return;
  }
  const category = { type: "category", data: labels },
    numeric = { type: "value" },
    horizontal = type === "horizontal_bar",
    scatter = type === "scatter";
  const series =
    type === "stacked_bar"
      ? data.columns.flatMap((c, i) =>
          i && rows.every((r) => typeof r[i] === "number")
            ? [
                {
                  name: c,
                  type: "bar",
                  stack: "total",
                  data: rows.map((r) => r[i]),
                },
              ]
            : [],
        )
      : [
          {
            type: scatter
              ? "scatter"
              : type === "area" || type === "line"
                ? "line"
                : "bar",
            name: data.columns[1],
            areaStyle: type === "area" ? {} : undefined,
            data: scatter ? rows.map((r) => [r[0], r[1]]) : values,
          },
        ];
  chart?.setOption(
    {
      ...base,
      grid: { left: 65, right: 20, bottom: 45, top: 25 },
      xAxis: horizontal || scatter ? numeric : category,
      yAxis: horizontal ? category : numeric,
      series,
    },
    true,
  );
}
onMounted(() => {
  chart = echarts.init(el.value!);
  observer = new ResizeObserver(() => chart?.resize());
  observer.observe(el.value!);
  draw();
});
watch(() => [props.data, props.type, preferences.dark], draw, { flush: "post" });
onBeforeUnmount(() => {
  observer?.disconnect();
  chart?.dispose();
});
</script>
<template>
  <div
    class="chart"
    ref="el"
    role="img"
    :aria-label="data.columns.join(' / ')"
  ></div>
</template>
