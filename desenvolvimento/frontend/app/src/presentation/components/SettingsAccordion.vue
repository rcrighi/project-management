<script setup lang="ts">
defineProps<{ title: string; open: boolean; badge?: string }>()
defineEmits<{ 'update:open': [value: boolean] }>()
</script>

<template>
  <div class="settings-accordion" :class="{ 'is-open': open }">
    <button type="button" class="settings-accordion-head" data-test="accordion-head" :aria-expanded="open" @click="$emit('update:open', !open)">
      <span v-if="$slots.icon" class="settings-accordion-icon"><slot name="icon" /></span>
      <span class="settings-accordion-title">{{ title }}</span>
      <span v-if="badge" class="settings-accordion-badge">{{ badge }}</span>
      <svg class="settings-accordion-chevron" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M6 9l6 6 6-6" /></svg>
    </button>
    <div v-if="open" class="settings-accordion-body" data-test="accordion-body"><slot /></div>
  </div>
</template>

<style scoped>
.settings-accordion { flex: none; overflow: hidden; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-md); }
.settings-accordion-head { display: flex; align-items: center; gap: 0.6rem; width: 100%; padding: 0.85rem 1rem; text-align: left; cursor: pointer; background: none; border: none; transition: background-color var(--dur-1) var(--ease); }
.settings-accordion-head:hover { background-color: var(--c-surface-2); }
.settings-accordion-head:hover .settings-accordion-title { color: var(--c-primary); }
.settings-accordion-head:focus-visible { outline: none; box-shadow: inset 0 0 0 2px var(--c-primary); }
.settings-accordion.is-open .settings-accordion-head { border-bottom: 1px solid var(--c-border); }
.settings-accordion-icon { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.6rem; height: 1.6rem; color: var(--c-primary); background-color: var(--c-primary-50); border-radius: 50%; }
.settings-accordion-icon :deep(svg) { width: 0.9rem; height: 0.9rem; }
.settings-accordion-title { flex: auto; font-size: var(--fs-xs); font-weight: 700; letter-spacing: 0.04em; text-transform: uppercase; color: var(--c-ink); transition: color var(--dur-1) var(--ease); }
.settings-accordion-badge { flex: none; padding: 0.15rem 0.55rem; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); background-color: var(--c-primary-50); border-radius: var(--radius-pill); }
.settings-accordion-chevron { flex: none; color: var(--c-text-faint); transition: transform var(--dur-2) var(--ease); }
.settings-accordion.is-open .settings-accordion-chevron { color: var(--c-primary); transform: rotate(180deg); }
.settings-accordion-body { display: flex; flex-direction: column; gap: 1rem; padding: 1.1rem 1.1rem 1.25rem; }
</style>
