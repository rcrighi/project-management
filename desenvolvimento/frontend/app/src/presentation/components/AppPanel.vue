<script setup lang="ts">
defineProps<{ title: string }>()
</script>

<template>
  <section class="app-panel">
    <header class="app-panel-header">
      <h2 class="app-panel-title">
        <span v-if="$slots.icon" class="app-panel-icon"><slot name="icon" /></span>
        {{ title }}
      </h2>
      <div class="app-panel-actions"><slot name="actions" /></div>
    </header>
    <div class="app-panel-body"><slot /></div>
  </section>
</template>

<style scoped>
.app-panel { overflow: hidden; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.app-panel-header { display: flex; align-items: center; justify-content: space-between; height: 3.5rem; padding: 0 var(--space-5); border-bottom: 1px solid var(--c-border); }
.app-panel-title { display: flex; align-items: center; gap: 0.7rem; margin: 0; font-size: var(--fs-display); font-weight: 700; letter-spacing: -0.01em; color: var(--c-primary); }
.app-panel-icon { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; color: var(--c-primary); background-color: var(--c-primary-50); border-radius: 50%; box-shadow: 0 0 0 5px #6e3f7514; }
.app-panel-icon :deep(svg) { width: 1.15rem; height: 1.15rem; }
.app-panel-actions { display: flex; align-items: center; gap: 0.75rem; }
.app-panel-body { padding: 1.5rem; }
</style>
