<script setup lang="ts">
import { locale } from './i18n'
</script>

<template>
  <!-- A chave remonta a tela ao trocar de idioma: textos calculados fora do template (rótulos do domínio, constantes) são refeitos sem recarregar. -->
  <RouterView :key="locale" />
</template>

<style>
body { margin: 0; }
</style>
