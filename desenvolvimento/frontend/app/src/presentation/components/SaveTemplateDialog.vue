<script setup lang="ts">
import { useI18n } from '../i18n'
import { reactive, watch } from 'vue'
import type { SaveTemplateInput } from '@/domain/templates/Template'
import { TEMPLATE_DESCRIPTION_MAX, TEMPLATE_NAME_MAX } from '@/domain/templates/TemplateRules'
import FormField from './FormField.vue'
const { tr, tl } = useI18n()

const props = defineProps<{ open: boolean; projectName: string; error?: string; busy?: boolean }>()
const emit = defineEmits<{ cancel: []; confirm: [input: SaveTemplateInput] }>()

const form = reactive<SaveTemplateInput>({ name: '', description: '', includeSchedule: true, includeBoard: true, includeExpenses: true })

watch(() => props.open, (open) => {
  if (!open) return
  Object.assign(form, { name: props.projectName, description: '', includeSchedule: true, includeBoard: true, includeExpenses: true })
})

const OPTIONS = [
  { key: 'includeSchedule' as const, icon: 'M3 5h8|M7 12h10|M13 19h8|M3 3v18', title: tl('Cronograma'), desc: tl('Tarefas, hierarquia, durações, vínculos e recursos. As datas viram deslocamentos a partir do início.') },
  { key: 'includeBoard' as const, icon: 'M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z|M9 3v18|M15 3v18', title: tl('Quadro'), desc: tl('Colunas do Kanban com cores, estados e limites de itens.') },
  { key: 'includeExpenses' as const, icon: 'M12 1v22|M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6', title: tl('Despesas'), desc: tl('Custos Capex/Opex, fixos e variáveis. Entram no novo projeto como previstos.') },
]
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="st-backdrop" data-test="save-template-dialog" @click.self="emit('cancel')">
      <form class="st" role="dialog" aria-modal="true" :aria-label="tr('saveTemplateDialog.salvarComoModelo')" novalidate @submit.prevent="emit('confirm', { ...form })" @keydown.esc="emit('cancel')">
        <header class="st-hero">
          <span class="st-glow" aria-hidden="true" />
          <span class="st-badge" aria-hidden="true">
            <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><rect x="3" y="3" width="18" height="18" rx="3" /><path d="M3 9h18" /><path d="M9 21V9" /></svg>
          </span>
          <span class="st-heading">
            <h2 class="st-title">{{ tr('saveTemplateDialog.salvarComoModelo') }}</h2>
            <p class="st-desc">{{ tr('saveTemplateDialog.guardaAEstruturaDeProjectname', { projectName }) }}</p>
          </span>
        </header>

        <div class="st-body">
          <FormField :label="tr('saveTemplateDialog.nomeDoModelo')" required>
            <input v-model="form.name" class="app-field-input st-name" type="text" :maxlength="TEMPLATE_NAME_MAX" data-test="template-name" />
          </FormField>
          <FormField :label="tr('common.descricao')">
            <textarea v-model="form.description" class="app-field-input st-text" rows="2" :maxlength="TEMPLATE_DESCRIPTION_MAX" :placeholder="tr('saveTemplateDialog.quandoUsarEsteModeloOpcional')" data-test="template-description" />
          </FormField>

          <fieldset class="st-opts">
            <legend>{{ tr('saveTemplateDialog.oQueSalvar') }}</legend>
            <label v-for="o in OPTIONS" :key="o.key" class="st-opt" :class="{ 'is-on': form[o.key] }">
              <input v-model="form[o.key]" type="checkbox" :data-test="`template-${o.key}`" />
              <span class="st-ico" aria-hidden="true">
                <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path v-for="d in o.icon.split('|')" :key="d" :d="d" /></svg>
              </span>
              <span class="st-opt-text"><b>{{ o.title }}</b><small>{{ o.desc }}</small></span>
              <span class="st-check" aria-hidden="true">
                <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3.4" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12 5 5 9-10" /></svg>
              </span>
            </label>
          </fieldset>

          <p v-if="error" class="st-error" role="alert" data-test="template-error">{{ error }}</p>
        </div>

        <footer class="st-actions">
          <button type="button" class="app-btn app-btn--outline" data-test="template-cancel" @click="emit('cancel')">{{ tr('common.cancelar') }}</button>
          <button type="submit" class="app-btn app-btn--primary" data-test="template-save" :disabled="busy">{{ busy ? tl('Salvando...') : tl('Salvar modelo') }}</button>
        </footer>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.st-backdrop { position: fixed; inset: 0; z-index: 90; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #1515158c; backdrop-filter: blur(4px); }
.st { display: flex; flex-direction: column; width: min(33rem, 100%); max-height: calc(100vh - 2rem); overflow: hidden; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-lg); }
.st-hero { position: relative; display: flex; flex: none; align-items: flex-start; gap: 1rem; padding: 1.25rem 1.5rem; overflow: hidden; color: #fff; background: linear-gradient(135deg, #43234a 0%, #6e3f75 55%, #d6b98c 130%); }
.st-glow { position: absolute; top: -90%; right: -8%; width: 16rem; height: 16rem; pointer-events: none; background: radial-gradient(circle, #ffffff40 0%, #fff0 70%); }
.st-badge { position: relative; display: inline-flex; flex: none; align-items: center; justify-content: center; width: 3rem; height: 3rem; background-color: #ffffff26; border: 1px solid #ffffff59; border-radius: 14px; box-shadow: 0 0 0 5px #ffffff1a; }
.st-heading { position: relative; min-width: 0; }
.st-title { margin: 0; font-size: 1.2rem; font-weight: 800; letter-spacing: -0.01em; }
.st-desc { margin: 0.25rem 0 0; font-size: 0.82rem; line-height: 1.4; color: #ffffffdb; }
.st-body { display: flex; flex-direction: column; gap: 1rem; padding: 1.25rem 1.5rem; overflow-y: auto; background: var(--c-canvas); }
.st-name { font-weight: 600; }
.st-text { resize: vertical; font-family: inherit; }
.st-opts { display: flex; flex-direction: column; gap: 0.5rem; min-width: 0; margin: 0; padding: 0; border: 0; }
.st-opts legend { margin-bottom: 0.45rem; padding: 0; font-size: var(--fs-sm); font-weight: 800; letter-spacing: 0.04em; text-transform: uppercase; color: var(--c-ink); }
.st-opt { position: relative; display: flex; align-items: center; gap: 0.8rem; padding: 0.7rem 0.9rem; cursor: pointer; background: var(--c-surface); border: 1.5px solid var(--c-border); border-radius: 14px; transition: border-color var(--dur-1) var(--ease), background-color var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease); }
.st-opt:hover { border-color: var(--c-primary-200); }
.st-opt.is-on { background: var(--c-primary-50); border-color: var(--c-primary); box-shadow: 0 0 0 3px color-mix(in srgb, var(--c-primary) 13%, transparent); }
.st-opt input { position: absolute; width: 1px; height: 1px; opacity: 0; }
.st-opt:has(input:focus-visible) { box-shadow: var(--ring); }
.st-ico { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.4rem; height: 2.4rem; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: 11px; transition: all var(--dur-1) var(--ease); }
.is-on .st-ico { color: #fff; background: linear-gradient(135deg, #6e3f75, #8a52a3); }
.st-opt-text { display: flex; flex: 1; flex-direction: column; gap: 0.1rem; min-width: 0; }
.st-opt-text b { color: var(--c-ink); }
.st-opt-text small { font-size: 0.78rem; line-height: 1.35; color: var(--c-text-muted); }
.st-check { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.3rem; height: 1.3rem; color: transparent; background: var(--c-surface); border: 2px solid var(--c-border-strong); border-radius: 50%; transition: all var(--dur-1) var(--ease); }
.is-on .st-check { color: #fff; background: var(--c-primary); border-color: var(--c-primary); }
.st-error { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }
.st-actions { display: flex; flex: none; justify-content: flex-end; gap: 0.75rem; padding: 0.9rem 1.5rem 1.1rem; background: var(--c-surface); border-top: 1px solid var(--c-border); }
@media (prefers-reduced-motion: reduce) { .st-opt, .st-ico, .st-check { transition: none; } }
</style>
