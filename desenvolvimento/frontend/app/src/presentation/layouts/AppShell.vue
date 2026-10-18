<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { container } from '@/infrastructure/di/container'
import simbolo from '../assets/simbolo.png'
import DeadlineAlertsBell from '../components/DeadlineAlertsBell.vue'
import UserNotificationsBell from '../components/UserNotificationsBell.vue'
import { useAppIdentity } from '../composables/useAppIdentity'
import { useSidebar } from '../composables/useSidebar'

defineProps<{ activeNav?: string }>()
const router = useRouter()
const route = useRoute()
/** Em telas estreitas o menu é uma gaveta sobre o conteúdo. */
const mobileOpen = ref(false)
const wide = computed(() => expanded.value || mobileOpen.value)
watch(() => route.fullPath, () => { mobileOpen.value = false })
const { appName, setAppName, isLoaded } = useAppIdentity()
const { expanded, toggle: toggleSidebar } = useSidebar()

onMounted(async () => {
  if (isLoaded()) return
  try {
    setAppName((await container.getPublicSettings.execute()).appName)
  } catch {
    // mantém o nome padrão se a API estiver indisponível
  }
})

const stroke = { fill: 'none', stroke: 'currentColor', 'stroke-width': 2, 'stroke-linecap': 'round', 'stroke-linejoin': 'round' } as const
// Itens do menu lateral; apenas "inicio" tem tela implementada por enquanto.
const items = [
  { key: 'inicio', title: 'Início', to: '/home', paths: ['M3 11l9-7 9 7', 'M5 10v9a1 1 0 0 0 1 1h4v-6h4v6h4a1 1 0 0 0 1-1v-9'] },
  { key: 'projetos', title: 'Projetos', to: '/projetos', paths: ['M10 10.5 8 13l2 2.5', 'm14 10.5 2 2.5-2 2.5', 'M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z'] },
  { key: 'ia', title: 'IA', to: '/ia', paths: ['M12 3l1.9 5.1L19 10l-5.1 1.9L12 17l-1.9-5.1L5 10l5.1-1.9z', 'M19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8z', 'M5 3l.6 1.4L7 5l-1.4.6L5 7l-.6-1.4L3 5l1.4-.6z'] },
  { key: 'usuarios', title: 'Usuários', paths: ['M9 11a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7z', 'M2.5 20a6.5 6.5 0 0 1 13 0', 'M16 4.3a3.5 3.5 0 0 1 0 6.4', 'M18 14.2a6.5 6.5 0 0 1 3.5 5.8'] },
]

function logout() {
  container.session.clear()
  router.push('/login')
}
</script>

<template>
  <div class="app-shell">
    <header class="app-header">
      <button class="header-icon-btn header-menu-btn" type="button" aria-label="Abrir menu" :aria-expanded="mobileOpen" data-test="mobile-menu" @click="mobileOpen = !mobileOpen">
        <svg width="22" height="22" viewBox="0 0 24 24" v-bind="stroke"><path d="M4 6h16" /><path d="M4 12h16" /><path d="M4 18h16" /></svg>
      </button>
      <div class="kronyx-brand">
        <img class="kronyx-symbol" :src="simbolo" alt="Kronyx" />
        <div class="kronyx-title" data-test="shell-app-name">{{ appName }}</div>
      </div>
      <div class="header-actions">
        <DeadlineAlertsBell />
        <UserNotificationsBell />
        <button class="header-icon-btn" title="Sair" data-test="logout" @click="logout">
          <svg width="18" height="18" viewBox="0 0 24 24" v-bind="stroke"><path d="M15 4h3a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-3" /><path d="M10 17l5-5-5-5" /><path d="M15 12H3" /></svg>
        </button>
        <button class="header-icon-btn" title="Idioma">
          <svg width="18" height="18" viewBox="0 0 24 24" v-bind="stroke"><circle cx="12" cy="12" r="9" /><path d="M3 12h18" /><path d="M12 3a15 15 0 0 1 0 18" /><path d="M12 3a15 15 0 0 0 0 18" /></svg>
        </button>
        <span class="header-version">Versão: 2027</span>
      </div>
    </header>

    <div class="app-shell-body">
      <div v-if="mobileOpen" class="sidebar-backdrop" @click="mobileOpen = false" />
      <aside class="app-sidebar" :class="{ 'is-expanded': wide, 'is-mobile-open': mobileOpen }" data-test="sidebar">
        <button class="sidebar-collapse-btn" :title="expanded ? 'Recolher menu' : 'Expandir menu'" :aria-label="expanded ? 'Recolher menu' : 'Expandir menu'" :aria-expanded="expanded" data-test="sidebar-toggle" @click="toggleSidebar">
          <svg width="20" height="20" viewBox="0 0 24 24" v-bind="stroke" :class="{ 'is-flipped': !expanded }"><rect x="3" y="4" width="18" height="16" rx="2" /><path d="M9 4v16" /><path d="M14 10l-2 2 2 2" /></svg>
        </button>
        <nav class="sidebar-nav">
          <template v-for="item in items" :key="item.key">
            <RouterLink v-if="item.to" :to="item.to" class="sidebar-nav-btn" :class="{ 'is-active': activeNav === item.key }" :title="item.title" :data-test="`nav-${item.key}`">
              <svg width="22" height="22" viewBox="0 0 24 24" v-bind="stroke"><path v-for="d in item.paths" :key="d" :d="d" /></svg>
              <span v-if="wide" class="sidebar-nav-label">{{ item.title }}</span>
            </RouterLink>
            <button v-else class="sidebar-nav-btn" :title="item.title" :data-test="`nav-${item.key}`">
              <svg width="22" height="22" viewBox="0 0 24 24" v-bind="stroke"><path v-for="d in item.paths" :key="d" :d="d" /></svg>
              <span v-if="wide" class="sidebar-nav-label">{{ item.title }}</span>
            </button>
          </template>
        </nav>
        <RouterLink to="/configuracoes" class="sidebar-nav-btn" :class="{ 'is-active': activeNav === 'configuracoes' }" title="Configurações" data-test="nav-configuracoes">
          <svg width="22" height="22" viewBox="0 0 24 24" v-bind="stroke"><circle cx="12" cy="12" r="3" /><path d="M19.4 13.5a7.6 7.6 0 0 0 0-3l2-1.4-2-3.4-2.3.9a7.4 7.4 0 0 0-2.6-1.5L14 2.5h-4l-.5 2.6a7.4 7.4 0 0 0-2.6 1.5l-2.3-.9-2 3.4 2 1.4a7.6 7.6 0 0 0 0 3l-2 1.4 2 3.4 2.3-.9c.76.66 1.64 1.17 2.6 1.5l.5 2.6h4l.5-2.6a7.4 7.4 0 0 0 2.6-1.5l2.3.9 2-3.4-2-1.4z" /></svg>
          <span v-if="wide" class="sidebar-nav-label">Configurações</span>
        </RouterLink>
      </aside>
      <main class="app-shell-content"><slot /></main>
    </div>

    <footer class="app-footer">
      <span>Copyright © 2026 <span class="text-brand">Kronyx</span>. Todos os direitos reservados.</span>
      <span class="app-footer-logo">Automate &nbsp;|&nbsp; Augment &nbsp;|&nbsp; Accelerate</span>
    </footer>
  </div>
</template>

<style scoped>
.app-shell { --shell-header: 4.25rem; --shell-footer: 2.75rem; --shell-pad: clamp(0.75rem, 2vw, 1.5rem); --view-h: calc(100vh - var(--shell-header) - var(--shell-footer) - 2 * var(--shell-pad)); display: flex; flex-direction: column; width: 100%; height: 100vh; overflow: hidden; }
@supports (height: 100dvh) { .app-shell { height: 100dvh; --view-h: calc(100dvh - var(--shell-header) - var(--shell-footer) - 2 * var(--shell-pad)); } }
.app-header { display: flex; flex: none; align-items: center; justify-content: space-between; height: var(--shell-header); padding: 0 clamp(0.75rem, 2vw, 1.5rem); background-color: var(--c-shell-header); box-shadow: 0 1px #00000040; }
.kronyx-brand { display: flex; align-items: center; gap: 0.75rem; }
.kronyx-symbol { flex: none; width: auto; height: 2rem; }
.kronyx-title { font-size: 1.15rem; font-weight: 500; line-height: 1.1; letter-spacing: 0.02em; color: var(--k-cream); }
.header-actions { display: flex; align-items: center; gap: 0.75rem; }
.header-icon-btn { display: inline-flex; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; color: #fff; cursor: pointer; background: none; border: none; border-radius: var(--radius-sm); transition: background-color var(--dur-1) var(--ease); }
.header-icon-btn:hover { background-color: #ffffff1f; }
.header-version { font-size: 0.8rem; font-weight: 600; white-space: nowrap; color: #dcdbd9; }
.app-shell-body { position: relative; display: flex; flex: auto; min-width: 0; min-height: 0; }
.app-sidebar { position: relative; display: flex; flex: none; flex-direction: column; align-items: center; width: 4.5rem; padding: 1rem 0; overflow: hidden; background: radial-gradient(120% 60% at 0% 0%, #8a52a3 0%, transparent 60%), radial-gradient(100% 50% at 100% 100%, #d6b98c40 0%, transparent 65%), linear-gradient(175deg, #5a2f66 0%, #43234a 45%, #1d0f22 100%); box-shadow: 4px 0 24px -8px #15151566; transition: width var(--dur-2) var(--ease); }
.app-sidebar::after { content: ''; position: absolute; inset: 0 0 0 auto; width: 1px; background: linear-gradient(180deg, #ffffff40, #ffffff0a 60%, transparent); pointer-events: none; }
.app-sidebar.is-expanded { align-items: stretch; width: 15rem; padding: 1rem 0.75rem; }
.sidebar-collapse-btn, .sidebar-nav-btn { position: relative; display: inline-flex; align-items: center; justify-content: center; width: 2.75rem; height: 2.75rem; color: #fff; text-decoration: none; cursor: pointer; background: none; border: 1px solid transparent; border-radius: var(--radius-md); opacity: 0.78; transition: opacity var(--dur-1) var(--ease), background-color var(--dur-1) var(--ease), transform var(--dur-1) var(--ease), border-color var(--dur-1) var(--ease), box-shadow var(--dur-2) var(--ease); }
.sidebar-collapse-btn { margin-bottom: 1rem; background-color: #ffffff14; }
.sidebar-collapse-btn svg { transition: transform var(--dur-2) var(--ease); }
.sidebar-collapse-btn svg.is-flipped { transform: scaleX(-1); }
.app-sidebar.is-expanded .sidebar-collapse-btn { align-self: flex-end; }
.app-sidebar.is-expanded .sidebar-nav { align-items: stretch; }
.app-sidebar.is-expanded .sidebar-nav-btn { justify-content: flex-start; gap: 0.85rem; width: 100%; padding: 0 0.9rem; box-sizing: border-box; }
.sidebar-nav-label { font-size: var(--fs-sm); font-weight: 600; letter-spacing: 0.01em; white-space: nowrap; }
.sidebar-collapse-btn:hover, .sidebar-nav-btn:hover { opacity: 1; background-color: #ffffff1f; backdrop-filter: blur(6px); }
.sidebar-nav-btn:hover:not(.is-active) { transform: translateX(2px); }
.sidebar-collapse-btn:focus-visible, .sidebar-nav-btn:focus-visible { outline: none; box-shadow: 0 0 0 2px #d6b98c; }
.sidebar-nav { display: flex; flex: auto; flex-direction: column; align-items: center; gap: 0.5rem; }
.sidebar-nav-btn.is-active { opacity: 1; background: linear-gradient(135deg, #ffffff38, #ffffff14); border-color: #ffffff3d; box-shadow: 0 8px 20px -8px #00000099, inset 0 1px 0 #ffffff40; }
.sidebar-nav-btn.is-active svg { filter: drop-shadow(0 0 6px #d6b98c99); }
.sidebar-nav-btn.is-active::before { content: ''; position: absolute; top: 50%; left: -0.9rem; width: 4px; height: 1.6rem; background: linear-gradient(180deg, #f3dfb8, #d6b98c); border-radius: 0 var(--radius-pill) var(--radius-pill) 0; box-shadow: 0 0 12px #d6b98cb3; transform: translateY(-50%); }
.app-sidebar.is-expanded .sidebar-nav-btn.is-active::before { left: -0.75rem; }
.app-shell-content { flex: auto; min-width: 0; min-height: 0; padding: var(--shell-pad); overflow-y: auto; background-color: var(--c-canvas); }
.app-footer { display: flex; flex: none; align-items: center; justify-content: space-between; height: var(--shell-footer); padding: 0 clamp(0.75rem, 2vw, 1.5rem); font-size: var(--fs-xs); color: #c2bfbc; background-color: var(--c-shell-header); }
.text-brand { color: var(--k-sand); }
.app-footer-logo { font-size: 0.65rem; letter-spacing: 0.3em; text-transform: uppercase; color: var(--k-sand); }

/* ---- Responsivo ---- */
.header-menu-btn { display: none; margin-right: 0.25rem; }
.kronyx-brand { min-width: 0; margin-right: auto; }
.kronyx-title { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.sidebar-backdrop { display: none; }
@media (max-width: 1100px) { .app-footer-logo { letter-spacing: 0.15em; } }
@media (max-width: 768px) {
  .app-shell { --shell-header: 3.5rem; --shell-footer: 2.25rem; }
  .header-menu-btn { display: inline-flex; }
  .header-version, .app-footer-logo { display: none; }
  .app-footer { justify-content: center; text-align: center; }
  .kronyx-symbol { height: 1.7rem; }
  .app-sidebar { position: fixed; top: var(--shell-header); bottom: var(--shell-footer); left: 0; z-index: 50; transform: translateX(-100%); visibility: hidden; transition: transform var(--dur-2) var(--ease), visibility 0s linear 0.18s; box-shadow: none; }
  .app-sidebar.is-mobile-open { transform: none; visibility: visible; transition-delay: 0s; box-shadow: 12px 0 40px -10px #000000aa; }
  .sidebar-collapse-btn { display: none; }
  .sidebar-nav-btn { height: 3rem; }
  .sidebar-backdrop { position: fixed; inset: var(--shell-header) 0 var(--shell-footer) 0; z-index: 40; display: block; background: #15151599; backdrop-filter: blur(2px); }
  .app-sidebar.is-expanded .sidebar-nav-btn.is-active::before { left: -0.75rem; }
}
@media (max-width: 420px) { .app-sidebar.is-expanded { width: min(15rem, 80vw); } }
</style>
