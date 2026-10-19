<script setup lang="ts">
import { useI18n } from '../i18n'
import { reactive, watch } from 'vue'
import { DEFAULT_WORK_DAYS, WEEKDAY_NAMES, WEEKDAY_SHORT, type ProjectCalendar } from '@/domain/calendars/ProjectCalendar'
import type { BaseCalendarInput } from '@/domain/calendars/ProjectCalendar'
import FormField from './FormField.vue'
const { tr, tl } = useI18n()

const props = defineProps<{ open: boolean; calendar: ProjectCalendar | null; error?: string; saving?: boolean }>()
const emit = defineEmits<{ close: []; save: [input: BaseCalendarInput] }>()

const form = reactive({ name: '', workDays: [...DEFAULT_WORK_DAYS], isDefault: false })

watch(() => props.open, (open) => {
  if (!open) return
  const c = props.calendar
  Object.assign(form, { name: c?.name ?? '', workDays: [...(c?.workDays ?? DEFAULT_WORK_DAYS)], isDefault: c?.isDefault ?? false })
})

const toggle = (d: number) => {
  const i = form.workDays.indexOf(d)
  if (i >= 0) form.workDays.splice(i, 1)
  else form.workDays.push(d)
}
const submit = () => emit('save', { name: form.name, workDays: [...form.workDays], isDefault: form.isDefault })
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="bc-backdrop" data-test="base-modal" @click.self="emit('close')">
      <form class="bc" novalidate @submit.prevent="submit">
        <button type="button" class="bc-x" :aria-label="tr('common.fechar')" @click="emit('close')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
        </button>
        <div class="bc-hero">
          <span class="bc-title">{{ calendar ? tl('Editar calendário base') : tl('Novo calendário base') }}</span>
          <p class="bc-subtitle">{{ tr('baseCalendarModal.defineASemanaUtilE') }}</p>
        </div>
        <div class="bc-body">
          <FormField :label="tr('common.nome')" required>
            <input v-model="form.name" class="app-field-input" type="text" maxlength="100" :placeholder="tr('baseCalendarModal.exCalendarioSaoPaulo')" data-test="base-name" />
          </FormField>
          <FormField :label="tr('baseCalendarModal.diasUteisDaSemana')">
            <div class="bc-days">
              <button v-for="(d, i) in WEEKDAY_SHORT" :key="d" type="button" class="bc-day" :class="{ 'is-on': form.workDays.includes(i) }" :aria-pressed="form.workDays.includes(i)" :title="WEEKDAY_NAMES[i]" :data-test="`base-day-${i}`" @click="toggle(i)">{{ d }}</button>
            </div>
          </FormField>
          <label class="bc-check">
            <input v-model="form.isDefault" type="checkbox" :disabled="calendar?.isDefault" data-test="base-default" />
            <span>{{ tr('baseCalendarModal.usarComoCalendarioPadraoDo') }} <small>{{ tr('baseCalendarModal.seguidoPorQuemNaoEscolher') }}</small></span>
          </label>
          <p v-if="error" class="bc-erro" role="alert" data-test="base-error">{{ error }}</p>
        </div>
        <div class="bc-footer">
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">{{ tr('common.cancelar') }}</button>
          <button type="submit" class="app-btn app-btn--primary" data-test="base-save" :disabled="saving">{{ saving ? tl('Salvando...') : tl('Salvar') }}</button>
        </div>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.bc-backdrop { position: fixed; inset: 0; z-index: 50; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #15151580; backdrop-filter: blur(3px); }
.bc { position: relative; width: 30rem; max-width: calc(100vw - 2rem); max-height: calc(100vh - 2rem); overflow-y: auto; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-lg); }
.bc-x { position: absolute; top: 0.7rem; right: 0.7rem; z-index: 1; display: inline-flex; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; color: #fff; cursor: pointer; background-color: #ffffff2e; border: none; border-radius: 50%; }
.bc-x:hover { background-color: #ffffff4d; }
.bc-hero { display: flex; flex-direction: column; gap: 0.35rem; padding: 1.4rem 1.75rem 1.1rem; color: #fff; background: linear-gradient(135deg, #6e3f75 0%, #d6b98c 100%); }
.bc-title { font-size: 1.15rem; font-weight: 800; letter-spacing: -0.01em; }
.bc-subtitle { margin: 0; font-size: 0.83rem; color: #ffffffde; }
.bc-body { display: flex; flex-direction: column; gap: 1rem; padding: 1.35rem 1.5rem; }
.bc-days { display: grid; grid-template-columns: repeat(7, 1fr); gap: 0.4rem; }
.bc-day { padding: 0.5rem 0; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: var(--c-text-faint); cursor: pointer; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: var(--radius-sm); transition: all var(--dur-1) var(--ease); }
.bc-day:hover { border-color: var(--c-primary); }
.bc-day:focus-visible { outline: none; box-shadow: var(--ring); }
.bc-day.is-on { color: #fff; background: var(--c-primary); border-color: var(--c-primary); }
.bc-check { display: flex; align-items: flex-start; gap: 0.6rem; font-size: var(--fs-sm); font-weight: 600; cursor: pointer; }
.bc-check input { margin-top: 0.25rem; accent-color: var(--c-primary); }
.bc-check small { font-weight: 400; color: var(--c-text-faint); }
.bc-erro { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }
.bc-footer { display: flex; justify-content: flex-end; gap: 0.75rem; padding: 0.9rem 1.5rem 1.25rem; }
</style>
