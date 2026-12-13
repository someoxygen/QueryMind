<script setup lang="ts">
import {
  Cpu,
  ScrollText,
  ShieldCheck,
  TriangleAlert,
  Users,
} from "@lucide/vue";
import { ref, onMounted } from "vue";
import { api } from "../api";
import { useI18n } from "vue-i18n";
const { locale } = useI18n();
const summary = ref<{
  users: number;
  workspaces: number;
  requests: number;
  tokens: number;
  models: { provider: string; model: string }[];
  disabled: string[];
}>();
const users = ref<{ id: string; email: string; lockoutEnd: string | null }[]>(
    [],
  ),
  events = ref<{ title: string; createdAt: string }[]>([]),
  error = ref("");
async function reload() {
  try {
    summary.value = await api("/admin/summary");
    users.value = await api("/admin/users");
    events.value = await api("/admin/events");
  } catch (e) {
    error.value = String(e);
  }
}
onMounted(reload);
async function change(path: string, enabled: boolean) {
  try {
    await api(path, { enabled });
    await reload();
  } catch (e) {
    error.value = String(e);
  }
}
</script>
<template>
  <article>
    <div class="cardhead">
      <div class="card-title">
        <span class="card-icon"><ShieldCheck :size="17" /></span>
        <h2>{{ locale === "tr" ? "Yönetim" : "Administration" }}</h2>
      </div>
    </div>
    <div v-if="error" role="alert" class="banner error">
      <TriangleAlert :size="16" /><span>{{ error }}</span>
    </div>
    <dl v-if="summary" class="stat-grid">
      <div
        v-for="k in ['users', 'workspaces', 'requests', 'tokens'] as const"
        :key="k"
        class="stat"
      >
        <dt>{{ k }}</dt>
        <dd>{{ summary[k] }}</dd>
      </div>
    </dl>
    <div class="asset-list">
      <details class="asset">
        <summary>
          <Users :size="15" /><span class="asset-title">{{
            locale === "tr" ? "Kullanıcılar" : "Users"
          }}</span
          ><span class="count-chip">{{ users.length }}</span>
        </summary>
        <ul class="member-list">
          <li v-for="u in users" :key="u.id">
            <span class="avatar" aria-hidden="true">{{
              u.email.slice(0, 1).toUpperCase()
            }}</span><span>{{ u.email }}</span>
            <button
              @click="
                change(
                  '/admin/users/' + u.id + '/lock',
                  !u.lockoutEnd || Date.parse(u.lockoutEnd) <= Date.now(),
                )
              "
            >
              {{
                u.lockoutEnd && Date.parse(u.lockoutEnd) > Date.now()
                  ? locale === "tr"
                    ? "Kilidi aç"
                    : "Unlock"
                  : locale === "tr"
                    ? "Kilitle"
                    : "Lock"
              }}
            </button>
          </li>
        </ul>
      </details>
      <details v-if="summary" class="asset">
        <summary>
          <Cpu :size="15" /><span class="asset-title">{{
            locale === "tr" ? "Onaylı modeller" : "Approved models"
          }}</span
          ><span class="count-chip">{{ summary.models.length }}</span>
        </summary>
        <p v-if="!summary.models.length">
          {{ locale === "tr" ? "Onaylı model yok" : "No approved models" }}
        </p>
        <ul class="member-list">
          <li v-for="m in summary.models" :key="m.provider">
            <span
              class="status-pill"
              :class="summary.disabled.includes(m.provider) ? 'off' : 'ok'"
              >{{ m.provider }}</span><code>{{ m.model }}</code>
            <button
              @click="
                change(
                  '/admin/providers/' + m.provider,
                  summary.disabled.includes(m.provider),
                )
              "
            >
              {{
                summary.disabled.includes(m.provider)
                  ? locale === "tr"
                    ? "Etkinleştir"
                    : "Enable"
                  : locale === "tr"
                    ? "Devre dışı bırak"
                    : "Disable"
              }}
            </button>
          </li>
        </ul>
      </details>
      <details class="asset">
        <summary>
          <ScrollText :size="15" /><span class="asset-title">{{
            locale === "tr" ? "Olaylar" : "Audit events"
          }}</span
          ><span class="count-chip">{{ events.length }}</span>
        </summary>
        <ul class="event-list">
          <li v-for="(e, i) in events" :key="i">
            <span>{{ e.title }}</span><time>{{
              new Date(e.createdAt).toLocaleString(locale)
            }}</time>
          </li>
        </ul>
      </details>
    </div>
  </article>
</template>
