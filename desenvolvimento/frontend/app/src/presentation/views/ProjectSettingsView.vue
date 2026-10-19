<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import ProjectNotificationSettingsPanel from '../components/ProjectNotificationSettingsPanel.vue'
import AppShell from '../layouts/AppShell.vue'
const { tr, tl } = useI18n()

const route = useRoute()
const router = useRouter()
const projectId = String(route.params.id)
const projectName = ref('')

/** Como na configuração do sistema: categorias à esquerda, o painel da categoria escolhida à direita. */
const categories = [
  { id: 'notifications', label: tl('Configuração de notificação'), description: tl('Avisos por e-mail, tipos de alteração e alertas de prazo deste projeto.') },
] as const
type CategoryId = (typeof categories)[number]['id']
const active = ref<CategoryId>('notifications')
const current = computed(() => categories.find((c) => c.id === active.value)!)
</script>

<template>
  <AppShell active-nav="projetos">
    <section class="app-panel cfg" data-test="project-settings">
      <header class="app-panel-header">
        <button type="button" class="cfg-back" data-test="back" :aria-label="tr('common.voltarParaProjetos')" :title="tr('common.voltarParaProjetos')" @click="router.push('/projetos')">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"><path d="M19 12H5" /><path d="M12 19l-7-7 7-7" /></svg>
        </button>
        <h1 class="app-panel-title">
          <span class="app-panel-icon">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="3" /><path d="M19.4 13.5a7.6 7.6 0 0 0 0-3l2-1.4-2-3.4-2.3.9a7.4 7.4 0 0 0-2.6-1.5L14 2.5h-4l-.5 2.6a7.4 7.4 0 0 0-2.6 1.5l-2.3-.9-2 3.4 2 1.4a7.6 7.6 0 0 0 0 3l-2 1.4 2 3.4 2.3-.9c.76.66 1.64 1.17 2.6 1.5l.5 2.6h4l.5-2.6a7.4 7.4 0 0 0 2.6-1.5l2.3.9 2-3.4-2-1.4z" /></svg>
          </span>
          {{ tr('projectSettings.configuracoesDoProjeto') }}
        </h1>
        <span v-if="projectName" class="cfg-project" data-test="project-name" :title="projectName">{{ projectName }}</span>
      </header>

      <div class="app-panel-body">
        <div class="cfgsis-layout">
          <aside class="cfgsis-categorias">
            <h2 class="cfgsis-categorias-titulo">{{ tr('projectSettings.configuracoes') }}</h2>
            <p class="cfgsis-categorias-subtitulo">{{ tr('projectSettings.ajusteAsPreferenciasDesteProjeto') }}</p>
            <nav class="cfgsis-categorias-lista">
              <button v-for="c in categories" :key="c.id" type="button" class="cfgsis-categoria-item" :class="{ 'is-active': active === c.id }" :data-test="`category-${c.id}`" @click="active = c.id">
                <span class="cfgsis-categoria-textos">
                  <span class="cfgsis-categoria-label">{{ c.label }}</span>
                  <span class="cfgsis-categoria-desc">{{ c.description }}</span>
                </span>
                <svg class="cfgsis-categoria-chevron" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M9 18l6-6-6-6" /></svg>
              </button>
            </nav>
          </aside>

          <section class="cfgsis-detail">
            <header class="cfgsis-detail-header">
              <span class="cfgsis-detail-icon">
                <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 8a6 6 0 0 0-12 0c0 7-3 9-3 9h18s-3-2-3-9" /><path d="M13.7 21a2 2 0 0 1-3.4 0" /></svg>
              </span>
              <h3 class="cfgsis-detail-titulo" data-test="panel-title">{{ current.label }}</h3>
            </header>
            <p class="cfgsis-detail-descricao">{{ current.description }}</p>
            <div class="cfgsis-detail-divider" />

            <ProjectNotificationSettingsPanel v-if="active === 'notifications'" :project-id="projectId" @loaded="projectName = $event" />
          </section>
        </div>
      </div>
    </section>
  </AppShell>
</template>

<style scoped>
.cfg { width: 100%; min-height: var(--view-h, calc(100vh - 10rem)); }
.app-panel { overflow: hidden; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.app-panel-header { display: flex; align-items: center; gap: 0.8rem; height: 3.5rem; padding: 0 var(--space-5); border-bottom: 1px solid var(--c-border); }
.app-panel-title { display: flex; align-items: center; gap: 0.7rem; margin: 0; font-size: var(--fs-display); font-weight: 700; letter-spacing: -0.01em; color: var(--c-primary); }
.app-panel-icon { display: inline-flex; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; color: var(--c-primary); background-color: var(--c-primary-50); border-radius: 50%; box-shadow: 0 0 0 5px #6e3f7514; }
.app-panel-body { padding: 1.5rem; }
.cfg-back { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; color: var(--c-text-muted); cursor: pointer; background: none; border: 1px solid var(--c-border-strong); border-radius: 50%; transition: all var(--dur-1) var(--ease); }
.cfg-back:hover { color: #fff; background: var(--c-primary); border-color: var(--c-primary); }
.cfg-project { max-width: 24rem; margin-left: auto; padding: 0.25rem 0.9rem; overflow: hidden; font-size: var(--fs-sm); font-weight: 700; text-overflow: ellipsis; white-space: nowrap; color: var(--c-primary); background: var(--c-primary-50); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); }
.cfgsis-layout { display: flex; align-items: flex-start; gap: var(--space-5); }
.cfgsis-categorias { display: flex; flex: none; flex-direction: column; width: 21rem; padding: var(--space-5); background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); box-sizing: border-box; }
.cfgsis-categorias-titulo { margin: 0 0 0.25rem; font-size: var(--fs-h2); font-weight: 800; color: var(--c-ink); }
.cfgsis-categorias-subtitulo { margin: 0 0 var(--space-4); padding-bottom: var(--space-4); font-size: var(--fs-sm); color: var(--c-text-muted); border-bottom: 1px solid var(--c-border); }
.cfgsis-categorias-lista { display: flex; flex-direction: column; gap: 0.35rem; }
.cfgsis-categoria-item { display: flex; align-items: center; gap: 0.6rem; padding: 0.7rem 0.8rem; text-align: left; cursor: pointer; background: none; border: 1px solid transparent; border-radius: var(--radius-md); transition: background-color var(--dur-1) var(--ease), border-color var(--dur-1) var(--ease); }
.cfgsis-categoria-item:hover { background-color: var(--c-surface-2); }
.cfgsis-categoria-item:focus-visible { outline: none; box-shadow: var(--ring); }
.cfgsis-categoria-item.is-active { background-color: var(--c-primary-50); border-color: var(--c-primary-200); }
.cfgsis-categoria-item.is-active .cfgsis-categoria-label { color: var(--c-primary); }
.cfgsis-categoria-textos { display: flex; flex: auto; flex-direction: column; gap: 0.15rem; min-width: 0; }
.cfgsis-categoria-label { font-size: var(--fs-body); font-weight: 700; color: var(--c-ink); transition: color var(--dur-1) var(--ease); }
.cfgsis-categoria-desc { font-size: var(--fs-xs); line-height: 1.4; color: var(--c-text-muted); }
.cfgsis-categoria-chevron { flex: none; color: var(--c-text-faint); }
.cfgsis-detail { display: flex; flex: auto; flex-direction: column; gap: 1rem; min-width: 0; padding: var(--space-5); background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-sm); }
.cfgsis-detail > * { flex: none; }
.cfgsis-detail-header { display: flex; align-items: center; gap: 0.6rem; }
.cfgsis-detail-icon { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; color: var(--c-primary); background-color: var(--c-primary-50); border-radius: 50%; box-shadow: 0 0 0 5px #6e3f7514; }
.cfgsis-detail-titulo { margin: 0; font-size: var(--fs-h2); font-weight: 700; color: var(--c-primary); }
.cfgsis-detail-descricao { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.cfgsis-detail-divider { height: 1px; background-color: var(--c-border); }
@media (max-width: 960px) { .cfgsis-layout { flex-direction: column; } .cfgsis-categorias { width: 100%; } .cfgsis-detail { width: 100%; box-sizing: border-box; } .cfg-project { display: none; } }
</style>
