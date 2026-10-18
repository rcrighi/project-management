<script setup lang="ts">
defineProps<{ label: string; required?: boolean }>()
</script>

<template>
  <div class="app-field">
    <label class="app-field-label">{{ label }}<span v-if="required" class="app-field-req"> *</span></label>
    <slot />
  </div>
</template>

<style scoped>
.app-field-label { display: block; margin-bottom: var(--space-2); font-size: var(--fs-sm); font-weight: 600; color: var(--c-text); }
.app-field-req { color: var(--c-danger); }
</style>
