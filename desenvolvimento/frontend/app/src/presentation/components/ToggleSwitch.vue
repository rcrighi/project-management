<script setup lang="ts">
defineProps<{ modelValue: boolean; label?: string; disabled?: boolean }>()
const emit = defineEmits<{ 'update:modelValue': [value: boolean] }>()
</script>

<template>
  <label class="app-toggle" :class="{ 'is-disabled': disabled }">
    <span class="app-toggle-switch" :class="{ 'is-on': modelValue }">
      <input
        class="app-toggle-input" type="checkbox" role="switch" data-test="toggle"
        :checked="modelValue" :disabled="disabled"
        @change="emit('update:modelValue', ($event.target as HTMLInputElement).checked)"
      />
      <span class="app-toggle-knob" />
    </span>
    <span v-if="label" class="app-toggle-label">{{ label }}</span>
  </label>
</template>

<style scoped>
.app-toggle { display: inline-flex; align-items: center; gap: 0.6rem; cursor: pointer; user-select: none; }
.app-toggle.is-disabled { cursor: not-allowed; opacity: 0.55; }
.app-toggle-label { font-size: var(--fs-sm); font-weight: 600; color: var(--c-text); }
.app-toggle-switch { position: relative; display: inline-block; flex: none; width: 2.6rem; height: 1.4rem; background-color: #cfccc9; border-radius: var(--radius-pill); transition: background-color var(--dur-2) var(--ease); }
.app-toggle-switch.is-on { background-color: var(--c-success-solid); }
.app-toggle-input { position: absolute; width: 100%; height: 100%; margin: 0; cursor: inherit; opacity: 0; }
.app-toggle-input:focus-visible + .app-toggle-knob { box-shadow: 0 1px 2px #15151559, var(--ring); }
.app-toggle-knob { position: absolute; top: 0.15rem; left: 0.15rem; width: 1.1rem; height: 1.1rem; background-color: #fff; border-radius: 50%; box-shadow: var(--shadow-xs), 0 1px 2px #15151540; transition: transform var(--dur-2) var(--ease); }
.app-toggle-switch.is-on .app-toggle-knob { transform: translateX(1.2rem); }
</style>
