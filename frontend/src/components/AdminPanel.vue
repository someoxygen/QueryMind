<script setup lang="ts">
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
    <h2>{{ locale === "tr" ? "Yönetim" : "Administration" }}</h2>
    <p v-if="error">{{ error }}</p>
    <dl v-if="summary">
      <template
        v-for="k in ['users', 'workspaces', 'requests', 'tokens'] as const"
        :key="k"
        ><dt>{{ k }}</dt>
        <dd>{{ summary[k] }}</dd></template
      >
    </dl>
    <details>
      <summary>{{ locale === "tr" ? "Kullanıcılar" : "Users" }}</summary>
      <p v-for="u in users" :key="u.id">
        {{ u.email }}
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
      </p>
    </details>
    <details v-if="summary">
      <summary>
        {{ locale === "tr" ? "Onaylı modeller" : "Approved models" }}
      </summary>
      <p v-if="!summary.models.length">
        {{ locale === "tr" ? "Onaylı model yok" : "No approved models" }}
      </p>
      <p v-for="m in summary.models" :key="m.provider">
        {{ m.model }}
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
      </p>
    </details>
    <details>
      <summary>{{ locale === "tr" ? "Olaylar" : "Audit events" }}</summary>
      <p v-for="(e, i) in events" :key="i">
        {{ e.title }} · {{ new Date(e.createdAt).toLocaleString(locale) }}
      </p>
    </details>
  </article>
</template>
