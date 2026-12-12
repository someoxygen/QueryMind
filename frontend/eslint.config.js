import vue from "eslint-plugin-vue";
import ts from "typescript-eslint";
export default [
  { ignores: ["dist/**", "test-results/**", "node_modules/**"] },
  ...vue.configs["flat/essential"],
  { files: ["**/*.ts"], languageOptions: { parser: ts.parser } },
  {
    files: ["**/*.vue"],
    languageOptions: { parserOptions: { parser: ts.parser } },
  },
  { rules: { "vue/multi-word-component-names": "off" } },
];
