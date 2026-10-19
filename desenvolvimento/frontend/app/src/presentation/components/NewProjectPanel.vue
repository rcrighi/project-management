<script setup lang="ts">
import { locale, useI18n } from '../i18n'
import { computed, ref, watch } from 'vue'
import type { ProjectTemplate } from '@/domain/templates/Template'
import { filterTemplates, templateContents } from '@/domain/templates/TemplateRules'
const { tr, tl } = useI18n()

const props = defineProps<{ open: boolean; templates: ProjectTemplate[]; loading?: boolean; error?: string }>()
const emit = defineEmits<{ close: []; choose: [template: ProjectTemplate | null]; delete: [template: ProjectTemplate] }>()

/** Nulo = projeto em branco. */
const selectedId = ref<string | null>(null)
const search = ref('')

watch(() => props.open, (open) => {
  if (!open) return
  selectedId.value = null
  search.value = ''
})

const visible = computed(() => filterTemplates(props.templates, search.value))
const selected = computed(() => props.templates.find((t) => t.id === selectedId.value) ?? null)
const date = (iso: string) => new Date(iso).toLocaleDateString(locale.value)
const proceed = () => emit('choose', selected.value)
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="np-backdrop" data-test="new-project-panel" @click.self="emit('close')">
      <section class="np" role="dialog" aria-modal="true" :aria-label="tr('newProjectPanel.novoProjeto')">
        <button type="button" class="np-x" :aria-label="tr('common.fechar')" data-test="np-close" @click="emit('close')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
        </button>

        <header class="np-hero">
          <span class="np-glow" aria-hidden="true" />
          <h2 class="np-title">{{ tr('newProjectPanel.novoProjeto') }}</h2>
          <p class="np-sub">{{ tr('newProjectPanel.comeceDoZeroOuReaproveite') }}</p>
        </header>

        <div class="np-body">
          <button type="button" class="np-blank" :class="{ 'is-selected': selectedId === null }" :aria-pressed="selectedId === null" data-test="np-blank" @click="selectedId = null" @dblclick="proceed">
            <span class="np-blank-ico" aria-hidden="true">
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14" /><path d="M5 12h14" /></svg>
            </span>
            <span class="np-blank-text"><b>{{ tr('newProjectPanel.projetoEmBranco') }}</b><small>{{ tr('newProjectPanel.cadastreOProjetoEMonte') }}</small></span>
            <span class="np-radio" aria-hidden="true" />
          </button>

          <div class="np-section">
            <h3>{{ tr('newProjectPanel.modelosSalvos') }} <small data-test="np-count">{{ templates.length }}</small></h3>
            <label v-if="templates.length > 3" class="np-search">
              <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="11" cy="11" r="7" /><path d="m20 20-3.5-3.5" /></svg>
              <input v-model="search" type="search" :placeholder="tr('newProjectPanel.buscarModelo')" :aria-label="tr('newProjectPanel.buscarModelo')" data-test="np-search" />
            </label>
          </div>

          <p v-if="error" class="np-error" role="alert" data-test="np-error">{{ error }}</p>
          <p v-else-if="loading" class="np-empty">{{ tr('newProjectPanel.carregandoModelos') }}</p>
          <div v-else-if="!templates.length" class="np-empty" data-test="np-empty">
            <svg width="30" height="30" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="3" width="18" height="18" rx="3" /><path d="M3 9h18" /><path d="M9 21V9" /></svg>
            <b>{{ tr('newProjectPanel.nenhumModeloSalvoAinda') }}</b>
            <span>{{ tr('newProjectPanel.emUmProjetoProntoUse') }}</span>
          </div>
          <p v-else-if="!visible.length" class="np-empty" data-test="np-no-match">{{ tr('newProjectPanel.nenhumModeloEncontrado') }}</p>

          <ul v-if="visible.length" class="np-grid">
            <li v-for="t in visible" :key="t.id">
              <div class="np-card" :class="{ 'is-selected': selectedId === t.id }" data-test="np-template">
                <button type="button" class="np-card-main" :aria-pressed="selectedId === t.id" data-test="np-pick" @click="selectedId = t.id" @dblclick="proceed">
                  <span class="np-card-top"><b :title="t.name">{{ t.name }}</b><span class="np-radio" aria-hidden="true" /></span>
                  <small class="np-desc">{{ t.description || tr('newProjectPanel.baseadoEmSourceprojectname', { sourceProjectName: t.sourceProjectName }) }}</small>
                  <span class="np-chips">
                    <span v-for="c in templateContents(t)" :key="c.key" class="np-chip" :class="`np-chip--${c.key}`">{{ c.label }}</span>
                    <span v-if="!templateContents(t).length" class="np-chip">{{ tr('newProjectPanel.soOCadastro') }}</span>
                  </span>
                  <small class="np-meta">{{ date(t.createdAt) }}<template v-if="t.createdBy"> · {{ t.createdBy }}</template></small>
                </button>
                <button type="button" class="np-del" :title="tr('newProjectPanel.excluirOModeloName', { name: t.name })" :aria-label="tr('newProjectPanel.excluirOModeloName', { name: t.name })" data-test="np-delete" @click="emit('delete', t)">
                  <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg>
                </button>
              </div>
            </li>
          </ul>
        </div>

        <footer class="np-footer">
          <span class="np-choice" data-test="np-choice">{{ selected ? `Modelo: ${selected.name}` : tl('Projeto em branco') }}</span>
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">{{ tr('common.cancelar') }}</button>
          <button type="button" class="app-btn app-btn--primary" data-test="np-continue" @click="proceed">{{ tr('newProjectPanel.continuar') }}</button>
        </footer>
      </section>
    </div>
  </Teleport>
</template>

<style scoped>
.np-backdrop { position: fixed; inset: 0; z-index: 50; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #15151585; backdrop-filter: blur(4px); }
.np { position: relative; display: flex; flex-direction: column; width: 46rem; max-width: 100%; max-height: calc(100vh - 2rem); overflow: hidden; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-lg); }
.np-x { position: absolute; top: 0.8rem; right: 0.8rem; z-index: 1; display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; color: #fff; cursor: pointer; background-color: #ffffff2e; border: none; border-radius: 50%; }
.np-x:hover { background-color: #ffffff4d; }
.np-hero { position: relative; flex: none; padding: 1.7rem 2rem 1.5rem; overflow: hidden; color: #fff; background: linear-gradient(135deg, #43234a 0%, #6e3f75 55%, #d6b98c 130%); }
.np-glow { position: absolute; top: -70%; right: -10%; width: 20rem; height: 20rem; pointer-events: none; background: radial-gradient(circle, #ffffff40 0%, #fff0 70%); }
.np-title { position: relative; margin: 0; font-size: 1.35rem; font-weight: 800; letter-spacing: -0.01em; }
.np-sub { position: relative; max-width: 32rem; margin: 0.35rem 0 0; font-size: 0.86rem; color: #ffffffdb; }
.np-body { display: flex; flex-direction: column; gap: 0.9rem; padding: 1.3rem 1.6rem; overflow-y: auto; }
.np-blank { display: flex; align-items: center; gap: 1rem; width: 100%; padding: 1rem 1.1rem; text-align: left; cursor: pointer; background: var(--c-surface-2); border: 1.5px dashed var(--c-border-strong); border-radius: 14px; transition: border-color var(--dur-1) var(--ease), background-color var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease); }
.np-blank:hover { border-color: var(--c-primary); }
.np-blank.is-selected { background: var(--c-primary-50); border: 1.5px solid var(--c-primary); box-shadow: 0 0 0 3px color-mix(in srgb, var(--c-primary) 16%, transparent); }
.np-blank-ico { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.9rem; height: 2.9rem; color: var(--c-primary); background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 12px; }
.np-blank-text { display: flex; flex: 1; flex-direction: column; gap: 0.15rem; min-width: 0; }
.np-blank-text b { color: var(--c-ink); }
.np-blank-text small { font-size: var(--fs-sm); color: var(--c-text-muted); }
.np-radio { flex: none; width: 1.1rem; height: 1.1rem; background: var(--c-surface); border: 2px solid var(--c-border-strong); border-radius: 50%; transition: all var(--dur-1) var(--ease); }
.is-selected .np-radio { background: radial-gradient(circle, var(--c-primary) 0 38%, var(--c-surface) 42%); border-color: var(--c-primary); }
.np-section { display: flex; align-items: center; justify-content: space-between; gap: 1rem; margin-top: 0.2rem; }
.np-section h3 { margin: 0; font-size: var(--fs-sm); font-weight: 800; letter-spacing: 0.04em; text-transform: uppercase; color: var(--c-text-muted); }
.np-section h3 small { margin-left: 0.3rem; padding: 0.05rem 0.45rem; font-size: 0.7rem; color: var(--c-primary); background: var(--c-primary-50); border-radius: 99px; }
.np-search { display: flex; align-items: center; gap: 0.4rem; width: 14rem; padding: 0.3rem 0.65rem; color: var(--c-text-muted); background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: 99px; }
.np-search input { flex: 1; min-width: 0; font: inherit; color: var(--c-text); background: none; border: 0; outline: none; }
.np-search:focus-within { box-shadow: var(--ring); }
.np-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 0.75rem; margin: 0; padding: 0; list-style: none; }
.np-card { position: relative; height: 100%; background: var(--c-surface); border: 1.5px solid var(--c-border); border-radius: 14px; transition: border-color var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease), transform var(--dur-1) var(--ease); }
.np-card:hover { border-color: var(--c-primary-200); box-shadow: var(--shadow-md, 0 6px 18px #0000001a); transform: translateY(-1px); }
.np-card.is-selected { background: var(--c-primary-50); border-color: var(--c-primary); box-shadow: 0 0 0 3px color-mix(in srgb, var(--c-primary) 16%, transparent); }
.np-card-main { display: flex; flex-direction: column; gap: 0.5rem; width: 100%; height: 100%; padding: 0.95rem 1rem 0.85rem; text-align: left; cursor: pointer; background: none; border: 0; border-radius: inherit; }
.np-card-main:focus-visible { outline: none; box-shadow: var(--ring); }
.np-card-top { display: flex; align-items: center; justify-content: space-between; gap: 0.6rem; padding-right: 1.6rem; }
.np-card-top b { overflow: hidden; color: var(--c-ink); text-overflow: ellipsis; white-space: nowrap; }
.np-desc { display: -webkit-box; overflow: hidden; font-size: var(--fs-sm); line-height: 1.35; color: var(--c-text-muted); -webkit-line-clamp: 2; -webkit-box-orient: vertical; }
.np-chips { display: flex; flex-wrap: wrap; gap: 0.35rem; }
.np-chip { padding: 0.12rem 0.55rem; font-size: 0.7rem; font-weight: 700; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: 99px; }
.np-chip--schedule { color: #4f2a56; background: #efe3f1; }
.np-chip--board { color: #0b5d70; background: #dff0f4; }
.np-chip--expenses { color: #1a6c4a; background: #def2e8; }
.np-meta { margin-top: auto; font-size: 0.72rem; color: var(--c-text-faint); }
.np-del { position: absolute; right: 0.5rem; bottom: 0.45rem; display: inline-flex; align-items: center; justify-content: center; width: 1.8rem; height: 1.8rem; color: var(--c-text-faint); cursor: pointer; background: transparent; border: 0; border-radius: 50%; opacity: 0; transition: opacity var(--dur-1) var(--ease); }
.np-card:hover .np-del, .np-del:focus-visible { opacity: 1; }
.np-del:hover { color: var(--c-danger); background: var(--c-danger-bg); }
.np-empty { display: flex; flex-direction: column; align-items: center; gap: 0.3rem; margin: 0; padding: 1.4rem 1rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-muted); border: 1px dashed var(--c-border); border-radius: 14px; }
.np-empty b { color: var(--c-ink); }
.np-error { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }
.np-footer { display: flex; flex: none; align-items: center; justify-content: flex-end; gap: 0.75rem; padding: 0.9rem 1.6rem 1.1rem; border-top: 1px solid var(--c-border); background: var(--c-surface-2); }
.np-choice { flex: 1; min-width: 0; overflow: hidden; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text-muted); text-overflow: ellipsis; white-space: nowrap; }
@media (max-width: 620px) { .np-grid { grid-template-columns: 1fr; } .np-search { width: 10rem; } .np-del { opacity: 1; } }
@media (prefers-reduced-motion: reduce) { .np-card, .np-blank, .np-radio { transition: none; } .np-card:hover { transform: none; } }
</style>
