<script setup lang="ts">
import { useI18n } from '../i18n'
const { tr } = useI18n()
defineProps<{ open: boolean; message: string; detail?: string; busy?: boolean; title?: string; confirmLabel?: string }>()
defineEmits<{ confirm: []; cancel: [] }>()
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="confirm-backdrop" data-test="confirm-dialog" @click.self="$emit('cancel')">
      <div class="confirm" role="alertdialog" aria-modal="true">
        <h2 class="confirm-title">{{ title ?? tr('confirm.title') }}</h2>
        <p class="confirm-msg">{{ message }}</p>
        <p v-if="detail" class="confirm-detail">{{ detail }}</p>
        <div class="confirm-actions">
          <button type="button" class="app-btn app-btn--outline" data-test="confirm-cancel" @click="$emit('cancel')">{{ tr('common.cancelar') }}</button>
          <button type="button" class="app-btn app-btn--danger" data-test="confirm-ok" :disabled="busy" @click="$emit('confirm')">{{ confirmLabel ?? tr('common.excluir') }}</button>
        </div>
      </div>
    </div>
  </Teleport>
</template>

<style scoped>
.confirm-backdrop { position: fixed; inset: 0; z-index: 90; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #1515158c; backdrop-filter: blur(3px); }
.confirm { width: min(26rem, 100%); padding: 1.5rem; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-lg); }
.confirm-title { margin: 0 0 0.5rem; font-size: var(--fs-h2); font-weight: 800; color: var(--c-ink); }
.confirm-msg { margin: 0; font-weight: 600; color: var(--c-text); }
.confirm-detail { margin: 0.4rem 0 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.confirm-actions { display: flex; justify-content: flex-end; gap: 0.75rem; margin-top: 1.25rem; }
</style>
