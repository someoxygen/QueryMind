<script setup lang="ts">
import type { Dataset } from "../api";
defineProps<{ data: Dataset; locale: string }>();
</script>
<template>
  <div class="scroll">
    <table>
      <thead>
        <tr>
          <th v-for="(c, i) in data.columns" :key="i">
            {{ c.replaceAll("_", " ") }}
          </th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="(row, i) in data.rows" :key="i">
          <td v-for="(cell, j) in row" :key="j">
            {{
              typeof cell === "number"
                ? new Intl.NumberFormat(locale, {
                    maximumFractionDigits: 2,
                  }).format(cell)
                : (cell ?? "—")
            }}
          </td>
        </tr>
      </tbody>
    </table>
  </div>
</template>
