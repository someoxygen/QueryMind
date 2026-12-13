<script setup lang="ts">
import { onMounted, onBeforeUnmount, ref, watch } from "vue";
import * as monaco from "monaco-editor/editor/editor.api";
import "monaco-editor/languages/definitions/sql/register";
import EditorWorker from "monaco-editor/editor/editor.worker.js?worker";
self.MonacoEnvironment = { getWorker: () => new EditorWorker() };
const model = defineModel<string>({ required: true });
const props = defineProps<{ dark: boolean }>();
const host = ref<HTMLElement>();
let instance: monaco.editor.IStandaloneCodeEditor | undefined;
onMounted(() => {
  instance = monaco.editor.create(host.value!, {
    value: model.value,
    language: "sql",
    theme: props.dark ? "vs-dark" : "vs",
    automaticLayout: true,
    minimap: { enabled: false },
    lineNumbersMinChars: 3,
    scrollBeyondLastLine: false,
    ariaLabel: "SQL",
    wordWrap: "on",
    fontSize: 14,
  });
  instance.onDidChangeModelContent(() => {
    model.value = instance!.getValue();
  });
});
watch(model, (v) => {
  if (instance && v !== instance.getValue()) instance.setValue(v);
});
watch(
  () => props.dark,
  (v) => monaco.editor.setTheme(v ? "vs-dark" : "vs"),
);
onBeforeUnmount(() => {
  const text = instance?.getModel();
  instance?.dispose();
  text?.dispose();
});
</script>
<template><div ref="host" class="sqlmonaco"></div></template>
<style scoped>
.sqlmonaco {
  height: 210px;
  margin: 14px 0;
  border: 1px solid var(--border);
  border-radius: 12px;
  overflow: hidden;
}
</style>
