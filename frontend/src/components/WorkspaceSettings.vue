<script setup lang="ts">
import { Info, Pencil, UserPlus, Users } from "@lucide/vue";
import { ref, onMounted } from "vue";
import { useI18n } from "vue-i18n";
import { api } from "../api";
const props = defineProps<{ wid: string }>();
const emit = defineEmits<{ renamed: [string] }>();
const { locale } = useI18n(),
  info = ref<{ owner: boolean; members: { id: string; email: string }[] }>(),
  email = ref(""),
  name = ref(""),
  message = ref(""),
  working = ref(false);
const path = () => "/workspaces/" + props.wid;
async function load() {
  info.value = await api(path() + "/settings");
}
async function apply(action: string) {
  working.value = true;
  message.value = "";
  try {
    await api(
      path() + "/" + action,
      action === "rename" ? { name: name.value } : { email: email.value },
    );
    if (action === "rename") emit("renamed", name.value);
    email.value = "";
    await load();
    message.value = locale.value === "tr" ? "Kaydedildi" : "Saved";
  } catch (e) {
    message.value = e instanceof Error ? e.message : "request_failed";
  } finally {
    working.value = false;
  }
}
onMounted(() => load().catch((e) => (message.value = e.message)));
</script>
<template>
  <article>
    <div class="cardhead">
      <div class="card-title">
        <span class="card-icon"><Users :size="17" /></span>
        <h2>{{ locale === "tr" ? "Üyeler" : "Workspace members" }}</h2>
        <span v-if="info?.members.length" class="count-chip">{{
          info.members.length
        }}</span>
      </div>
    </div>
    <ul class="member-list">
      <li v-for="m in info?.members" :key="m.id">
        <span class="avatar" aria-hidden="true">{{
          m.email.slice(0, 1).toUpperCase()
        }}</span><span>{{ m.email }}</span>
      </li>
    </ul>
    <div v-if="info?.owner" class="settings-forms">
      <form class="inlineform" @submit.prevent="apply('members')">
        <label
          >{{
            locale === "tr"
              ? "Kayıtlı kullanıcının e-postası"
              : "Registered member email"
          }}<input v-model="email" type="email" required /></label
        ><button class="outline" :disabled="working">
          <UserPlus :size="14" />{{
            locale === "tr" ? "Üye ekle" : "Add member"
          }}
        </button>
      </form>
      <form class="inlineform" @submit.prevent="apply('rename')">
        <label
          >{{ locale === "tr" ? "Çalışma alanı adı" : "Workspace name"
          }}<input v-model="name" required maxlength="80" /></label
        ><button class="outline" :disabled="working">
          <Pencil :size="14" />{{ locale === "tr" ? "Kaydet" : "Rename" }}
        </button>
      </form>
    </div>
    <div v-if="message" role="status" class="banner info">
      <Info :size="16" /><span>{{ message }}</span>
    </div>
  </article>
</template>
