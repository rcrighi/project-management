<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, reactive, watch } from 'vue'
import { EVENT_TYPES, eventTypeInfo, type CalendarEvent, type CalendarEventInput, type CalendarEventType, type CalendarKind } from '@/domain/calendars/ProjectCalendar'
import FormField from './FormField.vue'
const { tr, tl } = useI18n()

const props = defineProps<{ open: boolean; kind: CalendarKind; owner: string; event: CalendarEvent | null; date: string; error?: string; saving?: boolean }>()
const emit = defineEmits<{ close: []; save: [input: CalendarEventInput] }>()

const form = reactive<{ type: CalendarEventType; title: string; start: string; end: string }>({ type: 'Vacation', title: '', start: '', end: '' })
const types = computed(() => EVENT_TYPES.filter((t) => props.kind === 'Individual' || t.forBase))

watch(() => props.open, (open) => {
  if (!open) return
  const e = props.event
  const type: CalendarEventType = e?.type ?? (props.kind === 'Individual' ? 'Vacation' : 'Holiday')
  Object.assign(form, { type, title: e?.title ?? '', start: e?.start ?? props.date, end: e?.end ?? props.date })
})

// Mantém a data final sempre depois da inicial ao escolher o início.
watch(() => form.start, (start) => { if (start && form.end < start) form.end = start })

const submit = () => emit('save', { type: form.type, title: form.title.trim() || eventTypeInfo(form.type).label, start: form.start, end: form.end })
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="ev-backdrop" data-test="event-modal" @click.self="emit('close')">
      <form class="ev" novalidate @submit.prevent="submit">
        <button type="button" class="ev-x" :aria-label="tr('common.fechar')" @click="emit('close')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
        </button>
        <div class="ev-hero">
          <span class="ev-title">{{ event ? tl('Editar') : tl('Novo') }} {{ kind === 'Individual' ? 'evento' : 'feriado' }}</span>
          <p class="ev-subtitle">{{ kind === 'Individual' ? tr('calendarEventModal.calendarioDeOwner', { owner }) : tr('calendarEventModal.calendarioBaseOwner', { owner }) }}</p>
        </div>
        <div class="ev-body">
          <FormField :label="tr('common.tipo')">
            <div class="ev-types" role="radiogroup">
              <button v-for="t in types" :key="t.type" type="button" role="radio" :aria-checked="form.type === t.type" class="ev-type" :class="[`ev-type--${t.type}`, { 'is-on': form.type === t.type }]" :data-test="`event-type-${t.type}`" @click="form.type = t.type">{{ t.label }}</button>
            </div>
            <p class="ev-hint">{{ eventTypeInfo(form.type).hint }}</p>
          </FormField>
          <FormField :label="tr('calendarEventModal.titulo')" required>
            <input v-model="form.title" class="app-field-input" type="text" maxlength="100" :placeholder="eventTypeInfo(form.type).label" data-test="event-title" />
          </FormField>
          <div class="ev-dates">
            <FormField :label="tr('calendarEventModal.de')" required><input v-model="form.start" class="app-field-input" type="date" data-test="event-start" /></FormField>
            <FormField :label="tr('calendarEventModal.ate')" required><input v-model="form.end" class="app-field-input" type="date" :min="form.start" data-test="event-end" /></FormField>
          </div>
          <p v-if="error" class="ev-erro" role="alert" data-test="event-error">{{ error }}</p>
        </div>
        <div class="ev-footer">
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">{{ tr('common.cancelar') }}</button>
          <button type="submit" class="app-btn app-btn--primary" data-test="event-save" :disabled="saving">{{ saving ? tl('Salvando...') : tl('Salvar') }}</button>
        </div>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.ev-backdrop { position: fixed; inset: 0; z-index: 50; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #15151580; backdrop-filter: blur(3px); }
.ev { position: relative; width: 30rem; max-width: calc(100vw - 2rem); max-height: calc(100vh - 2rem); overflow-y: auto; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-lg); }
.ev-x { position: absolute; top: 0.7rem; right: 0.7rem; z-index: 1; display: inline-flex; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; color: #fff; cursor: pointer; background-color: #ffffff2e; border: none; border-radius: 50%; }
.ev-x:hover { background-color: #ffffff4d; }
.ev-hero { display: flex; flex-direction: column; gap: 0.35rem; padding: 1.4rem 1.75rem 1.1rem; color: #fff; background: linear-gradient(135deg, #6e3f75 0%, #d6b98c 100%); }
.ev-title { font-size: 1.15rem; font-weight: 800; letter-spacing: -0.01em; }
.ev-subtitle { margin: 0; font-size: 0.83rem; color: #ffffffde; }
.ev-body { display: flex; flex-direction: column; gap: 1rem; padding: 1.35rem 1.5rem; }
.ev-types { display: flex; flex-wrap: wrap; gap: 0.4rem; }
.ev-type { padding: 0.35rem 0.95rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.ev-type:hover { border-color: var(--c-primary); color: var(--c-primary); }
.ev-type:focus-visible { outline: none; box-shadow: var(--ring); }
.ev-type.is-on { color: #fff; border-color: transparent; }
.ev-type--Holiday.is-on { background: #d98e1f; }
.ev-type--Other.is-on { background: #a58a5a; }
.ev-type--Vacation.is-on { background: var(--c-primary); }
.ev-type--Leave.is-on { background: var(--c-danger-solid); }
.ev-type--TimeOff.is-on { background: #6f8f75; }
.ev-hint { margin: 0.4rem 0 0; font-size: 0.78rem; color: var(--c-text-faint); }
.ev-dates { display: grid; grid-template-columns: 1fr 1fr; gap: 0.75rem; }
.ev-erro { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }
.ev-footer { display: flex; justify-content: flex-end; gap: 0.75rem; padding: 0.9rem 1.5rem 1.25rem; }
</style>
