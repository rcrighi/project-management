<script setup lang="ts">
import { useI18n } from '../i18n'
import { ref, watch } from 'vue'
import { MAX_SHIFT_DAYS } from '@/domain/shared/DateShift'
import FormField from './FormField.vue'
const { tr, tl } = useI18n()

const props = defineProps<{
  open: boolean
  title: string
  /** Texto que explica o que será copiado. */
  description: string
  /** Quando informado, pede o nome da cópia já preenchido com este valor. */
  defaultName?: string
  error?: string
  busy?: boolean
}>()
const emit = defineEmits<{ cancel: []; confirm: [payload: { name: string | null; shiftDays: number }] }>()

const name = ref('')
const shift = ref(false)
const days = ref(7)

watch(() => props.open, (open) => {
  if (!open) return
  name.value = props.defaultName ?? ''
  shift.value = false
  days.value = 7
})

const QUICK = [-7, 7, 14, 30]
const quick = (n: number) => { days.value = n }

function submit() {
  emit('confirm', { name: props.defaultName === undefined ? null : name.value, shiftDays: shift.value ? Number(days.value) : 0 })
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="dup-backdrop" data-test="duplicate-dialog" @click.self="emit('cancel')">
      <form class="dup" role="dialog" aria-modal="true" :aria-label="title" novalidate @submit.prevent="submit" @keydown.esc="emit('cancel')">
        <header class="dup-hero">
          <span class="dup-glow" aria-hidden="true" />
          <span class="dup-badge" aria-hidden="true">
            <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="9" y="9" width="12" height="12" rx="2" /><path d="M5 15H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1h10a1 1 0 0 1 1 1v1" /></svg>
          </span>
          <span class="dup-heading">
            <h2 class="dup-title">{{ title }}</h2>
            <p class="dup-desc">{{ description }}</p>
          </span>
        </header>

        <div class="dup-body">
          <FormField v-if="defaultName !== undefined" :label="tr('duplicateDialog.nomeDaCopia')">
            <input v-model="name" class="app-field-input dup-name" type="text" maxlength="200" data-test="duplicate-name" />
          </FormField>

          <div class="dup-card" :class="{ 'is-on': shift }">
            <label class="dup-switch">
              <input v-model="shift" type="checkbox" data-test="duplicate-shift" />
              <span class="dup-track" aria-hidden="true"><span class="dup-thumb" /></span>
              <span class="dup-switch-text"><b>{{ tr('duplicateDialog.deslocarAsDatasDaCopia') }}</b><small>{{ shift ? tl('Todas as datas serão somadas ao número de dias abaixo.') : tl('As datas da cópia serão iguais às do original.') }}</small></span>
            </label>
            <div v-if="shift" class="dup-shift">
              <div class="dup-days-row">
                <input v-model.number="days" class="app-field-input dup-days" type="number" step="1" :min="-MAX_SHIFT_DAYS" :max="MAX_SHIFT_DAYS" :aria-label="tr('duplicateDialog.diasDeDeslocamento')" data-test="duplicate-days" />
                <span>{{ tr('duplicateDialog.diasCorridos') }}</span>
                <span class="dup-quick">
                  <button v-for="n in QUICK" :key="n" type="button" class="dup-chip" :class="{ 'is-on': days === n }" @click="quick(n)">{{ n > 0 ? '+' : '' }}{{ n }}</button>
                </span>
              </div>
              <small>{{ tr('duplicateDialog.useValoresNegativosParaAntecipar') }}</small>
            </div>
          </div>

          <p v-if="error" class="dup-error" role="alert" data-test="duplicate-error">{{ error }}</p>
        </div>

        <footer class="dup-actions">
          <button type="button" class="app-btn app-btn--outline" data-test="duplicate-cancel" @click="emit('cancel')">{{ tr('common.cancelar') }}</button>
          <button type="submit" class="app-btn app-btn--primary" data-test="duplicate-ok" :disabled="busy || (defaultName !== undefined && !name.trim())">{{ tr('common.duplicar') }}</button>
        </footer>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.dup-backdrop { position: fixed; inset: 0; z-index: 90; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #1515158c; backdrop-filter: blur(4px); }
.dup { display: flex; flex-direction: column; width: min(31rem, 100%); max-height: calc(100vh - 2rem); overflow: hidden; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-lg); }
.dup-hero { position: relative; display: flex; flex: none; align-items: flex-start; gap: 1rem; padding: 1.25rem 1.5rem; overflow: hidden; color: #fff; background: linear-gradient(135deg, #43234a 0%, #6e3f75 55%, #d6b98c 130%); }
.dup-glow { position: absolute; top: -90%; right: -8%; width: 16rem; height: 16rem; pointer-events: none; background: radial-gradient(circle, #ffffff40 0%, #fff0 70%); }
.dup-badge { position: relative; display: inline-flex; flex: none; align-items: center; justify-content: center; width: 3rem; height: 3rem; background-color: #ffffff26; border: 1px solid #ffffff59; border-radius: 14px; box-shadow: 0 0 0 5px #ffffff1a; }
.dup-heading { position: relative; min-width: 0; }
.dup-title { margin: 0; font-size: 1.2rem; font-weight: 800; letter-spacing: -0.01em; }
.dup-desc { margin: 0.25rem 0 0; font-size: 0.82rem; line-height: 1.4; color: #ffffffdb; }
.dup-body { display: flex; flex-direction: column; gap: 1rem; padding: 1.25rem 1.5rem; overflow-y: auto; background: var(--c-canvas); }
.dup-name { font-weight: 600; }
.dup-card { display: flex; flex-direction: column; gap: 0.8rem; padding: 0.9rem 1rem; background: var(--c-surface); border: 1.5px solid var(--c-border); border-radius: 14px; transition: border-color var(--dur-1) var(--ease), background-color var(--dur-1) var(--ease); }
.dup-card.is-on { background: var(--c-primary-50); border-color: var(--c-primary-200); }
.dup-switch { display: flex; align-items: center; gap: 0.8rem; cursor: pointer; }
.dup-switch input { position: absolute; width: 1px; height: 1px; opacity: 0; }
.dup-track { position: relative; flex: none; width: 2.5rem; height: 1.4rem; background: var(--c-border-strong); border-radius: 99px; transition: background-color var(--dur-1) var(--ease); }
.dup-thumb { position: absolute; top: 0.18rem; left: 0.18rem; width: 1.04rem; height: 1.04rem; background: #fff; border-radius: 50%; box-shadow: 0 1px 3px #0003; transition: transform var(--dur-1) var(--ease); }
.dup-switch input:checked + .dup-track { background: var(--c-primary); }
.dup-switch input:checked + .dup-track .dup-thumb { transform: translateX(1.1rem); }
.dup-switch input:focus-visible + .dup-track { box-shadow: var(--ring); }
.dup-switch-text { display: flex; flex-direction: column; gap: 0.1rem; }
.dup-switch-text b { color: var(--c-ink); }
.dup-switch-text small, .dup-shift small { font-size: 0.78rem; color: var(--c-text-muted); }
.dup-shift { display: flex; flex-direction: column; gap: 0.5rem; padding-top: 0.8rem; border-top: 1px dashed var(--c-primary-200); }
.dup-days-row { display: flex; flex-wrap: wrap; align-items: center; gap: 0.6rem; font-size: var(--fs-sm); color: var(--c-text-muted); }
.dup-days { width: 6rem; font-weight: 700; text-align: center; }
.dup-quick { display: flex; gap: 0.35rem; margin-left: auto; }
.dup-chip { padding: 0.25rem 0.65rem; font: inherit; font-size: 0.78rem; font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: 1.5px solid var(--c-border); border-radius: 99px; }
.dup-chip:hover { color: var(--c-primary); border-color: var(--c-primary-200); }
.dup-chip.is-on { color: var(--c-primary-600); background: var(--c-surface); border-color: var(--c-primary); }
.dup-error { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }
.dup-actions { display: flex; flex: none; justify-content: flex-end; gap: 0.75rem; padding: 0.9rem 1.5rem 1.1rem; background: var(--c-surface); border-top: 1px solid var(--c-border); }
@media (prefers-reduced-motion: reduce) { .dup-card, .dup-track, .dup-thumb { transition: none; } }
</style>
