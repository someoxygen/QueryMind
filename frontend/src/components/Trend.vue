<script setup lang="ts">
import { onMounted, onBeforeUnmount, ref, watch } from "vue";
import * as echarts from "echarts/core";
import { LineChart, BarChart } from "echarts/charts";
import { GridComponent, TooltipComponent } from "echarts/components";
import { CanvasRenderer } from "echarts/renderers";
import type { Dataset } from "../api";
import { usePreferences } from "../preferences";
echarts.use([
  LineChart,
  BarChart,
  GridComponent,
  TooltipComponent,
  CanvasRenderer,
]);
const props = defineProps<{ data: Dataset; bar?: boolean; locale: string }>();
const el = ref<HTMLElement>();
const preferences = usePreferences();
let chart: echarts.ECharts | undefined, observer: ResizeObserver | undefined;
function draw() {
  const styles = getComputedStyle(el.value!);
  const color = styles.getPropertyValue("--accent").trim();
  const muted = styles.getPropertyValue("--muted").trim();
  chart?.setOption(
    {
      animation: false,
      grid: { left: 48, right: 15, top: 16, bottom: 28 },
      tooltip: { trigger: "axis", renderMode: "richText" },
      xAxis: {
        type: "category",
        boundaryGap: !!props.bar,
        data: props.data.rows.map((r) =>
          String(r[0]).match(/^\d{4}-\d{2}$/)
            ? new Intl.DateTimeFormat(props.locale, {
                month: "short",
                timeZone: "UTC",
              }).format(new Date(r[0] + "-01T00:00Z"))
            : String(r[0]),
        ),
        axisLine: { show: false },
        axisTick: { show: false },
        axisLabel: { color: muted, fontSize: 11 },
      },
      yAxis: {
        type: "value",
        splitNumber: 4,
        axisLabel: {
          color: muted,
          formatter: (v: number) =>
            Intl.NumberFormat(props.locale, { notation: "compact" }).format(v),
        },
        splitLine: { lineStyle: { color: styles.getPropertyValue("--border").trim(), type: "dashed" } },
      },
      series: [
        {
          type: props.bar ? "bar" : "line",
          smooth: 0.22,
          showSymbol: false,
          data: props.data.rows.map((r) => Number(r[1])),
          itemStyle: { color },
          lineStyle: { width: 3 },
          areaStyle: {
            color: new echarts.graphic.LinearGradient(0, 0, 0, 1, [
              { offset: 0, color: "#9482ef77" },
              { offset: 1, color: "#9482ef05" },
            ]),
          },
        },
      ],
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
watch(() => [props.data, props.bar, props.locale, preferences.dark], draw, { flush: "post" });
onBeforeUnmount(() => {
  observer?.disconnect();
  chart?.dispose();
});
</script>
<template>
  <div
    ref="el"
    class="chart"
    role="img"
    :aria-label="data.columns.join(' / ')"
  ></div>
</template>
