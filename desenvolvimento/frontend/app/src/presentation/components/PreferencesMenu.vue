<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { useI18n } from '../i18n'
import { useTheme, type ThemePreference } from '../composables/useTheme'

withDefaults(defineProps<{ variant?: 'header' | 'floating' }>(), { variant: 'header' })

const { tr, locale, setLocale, locales } = useI18n()
const { preference, setTheme } = useTheme()
const open = ref(false)
const root = ref<HTMLElement | null>(null)

const themes: { key: ThemePreference; label: string }[] = [
  { key: 'light', label: 'prefs.themeLight' },
  { key: 'dark', label: 'prefs.themeDark' },
  { key: 'system', label: 'prefs.themeSystem' },
]

function onDocClick(e: MouseEvent) {
  if (open.value && root.value && !root.value.contains(e.target as Node)) open.value = false
}
function onKey(e: KeyboardEvent) {
  if (e.key === 'Escape') open.value = false
}
onMounted(() => { document.addEventListener('mousedown', onDocClick); document.addEventListener('keydown', onKey) })
onBeforeUnmount(() => { document.removeEventListener('mousedown', onDocClick); document.removeEventListener('keydown', onKey) })

const stroke = { fill: 'none', stroke: 'currentColor', 'stroke-width': 2, 'stroke-linecap': 'round', 'stroke-linejoin': 'round' } as const
</script>

<template>
  <div ref="root" class="prefs" :class="`prefs--${variant}`">
    <button class="prefs-btn" type="button" :title="tr('prefs.title')" :aria-label="tr('prefs.title')" :aria-expanded="open" aria-haspopup="true" data-test="prefs-toggle" @click="open = !open">
      <svg width="18" height="18" viewBox="0 0 24 24" v-bind="stroke"><circle cx="12" cy="12" r="9" /><path d="M3 12h18" /><path d="M12 3a15 15 0 0 1 0 18" /><path d="M12 3a15 15 0 0 0 0 18" /></svg>
    </button>
    <Transition name="prefs-pop">
      <div v-if="open" class="prefs-pop" role="menu" data-test="prefs-menu">
        <p class="prefs-title">{{ tr('prefs.language') }}</p>
        <div class="prefs-langs">
          <button v-for="l in locales" :key="l.code" type="button" role="menuitemradio" class="prefs-item" :class="{ 'is-on': locale === l.code }" :aria-checked="locale === l.code" :data-test="`locale-${l.code}`" @click="setLocale(l.code)">
            <span class="prefs-short">{{ l.short }}</span>
            <span class="prefs-label">{{ l.label }}</span>
            <svg class="prefs-check" width="16" height="16" viewBox="0 0 24 24" v-bind="stroke" aria-hidden="true"><path d="M5 12.5l4.5 4.5L19 7.5" /></svg>
          </button>
        </div>
        <div class="prefs-sep" />
        <p class="prefs-title">{{ tr('prefs.theme') }}</p>
        <div class="prefs-themes">
          <button v-for="th in themes" :key="th.key" type="button" role="menuitemradio" class="prefs-theme" :class="{ 'is-on': preference === th.key }" :aria-checked="preference === th.key" :data-test="`theme-${th.key}`" @click="setTheme(th.key)">
            <svg width="16" height="16" viewBox="0 0 24 24" v-bind="stroke" aria-hidden="true">
              <template v-if="th.key === 'light'"><circle cx="12" cy="12" r="4" /><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4" /></template>
              <path v-else-if="th.key === 'dark'" d="M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z" />
              <template v-else><rect x="3" y="4" width="18" height="12" rx="2" /><path d="M8 20h8M12 16v4" /></template>
            </svg>
            <span>{{ tr(th.label) }}</span>
          </button>
        </div>
      </div>
    </Transition>
  </div>
</template>

<style scoped>
.prefs { position: relative; }
.prefs-btn { display: inline-flex; align-items: center; justify-content: center; width: 2.1rem; height: 2.1rem; color: #fff; cursor: pointer; background: none; border: none; border-radius: var(--radius-sm); transition: background-color var(--dur-1) var(--ease); }
.prefs-btn:hover { background-color: #ffffff1f; }
.prefs-btn:focus-visible { outline: none; box-shadow: 0 0 0 2px var(--k-sand); }
.prefs--floating { position: fixed; top: 1rem; right: 1rem; z-index: 20; }
.prefs--floating .prefs-btn { background-color: #15151599; backdrop-filter: blur(6px); }
.prefs-pop { position: absolute; top: calc(100% + 0.5rem); right: 0; z-index: 60; display: flex; flex-direction: column; gap: 0.25rem; width: 16rem; padding: 0.6rem; color: var(--c-text); background-color: color-mix(in srgb, var(--c-surface) 92%, transparent); backdrop-filter: blur(14px) saturate(1.4); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-lg); transform-origin: top right; }
.prefs--floating .prefs-pop { top: calc(100% + 0.5rem); }
.prefs-pop-enter-active, .prefs-pop-leave-active { transition: opacity var(--dur-2) var(--ease), transform var(--dur-2) var(--ease); }
.prefs-pop-enter-from, .prefs-pop-leave-to { opacity: 0; transform: translateY(-6px) scale(0.96); }
.prefs-title { margin: 0.3rem 0.5rem 0.2rem; font-size: var(--fs-xs); font-weight: 700; letter-spacing: 0.08em; text-transform: uppercase; color: var(--c-text-faint); }
.prefs-langs { display: flex; flex-direction: column; gap: 0.2rem; }
.prefs-item { display: flex; align-items: center; gap: 0.7rem; padding: 0.5rem 0.6rem; font: inherit; font-size: var(--fs-sm); color: var(--c-text); text-align: left; cursor: pointer; background: none; border: 1px solid transparent; border-radius: var(--radius-md); transition: background-color var(--dur-1) var(--ease), border-color var(--dur-1) var(--ease); }
.prefs-item:hover { background-color: var(--c-surface-3); }
.prefs-item:focus-visible { outline: none; box-shadow: var(--ring); }
.prefs-item.is-on { font-weight: 600; color: var(--c-primary); background-color: var(--c-primary-50); border-color: var(--c-primary-200); }
.prefs-short { display: inline-flex; align-items: center; justify-content: center; flex: none; width: 2rem; height: 2rem; font-size: var(--fs-xs); font-weight: 700; letter-spacing: 0.03em; color: var(--c-text-muted); background-color: var(--c-surface-3); border-radius: var(--radius-sm); transition: background-color var(--dur-1) var(--ease), color var(--dur-1) var(--ease); }
.prefs-item.is-on .prefs-short { color: #fff; background: linear-gradient(135deg, var(--c-primary), var(--c-primary-600)); }
.prefs-label { flex: 1; }
.prefs-check { flex: none; color: var(--c-primary); opacity: 0; transform: scale(0.6); transition: opacity var(--dur-2) var(--ease), transform var(--dur-2) var(--ease); }
.prefs-item.is-on .prefs-check { opacity: 1; transform: scale(1); }
.prefs-sep { height: 1px; margin: 0.4rem 0.25rem; background-color: var(--c-border); }
.prefs-themes { display: flex; gap: 0.2rem; padding: 0.2rem; background-color: var(--c-surface-3); border-radius: var(--radius-md); }
.prefs-theme { display: flex; flex: 1; flex-direction: column; align-items: center; gap: 0.25rem; padding: 0.45rem 0.2rem; font: inherit; font-size: var(--fs-xs); font-weight: 600; color: var(--c-text-muted); cursor: pointer; background: none; border: none; border-radius: var(--radius-sm); transition: background-color var(--dur-1) var(--ease), color var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease); }
.prefs-theme:hover { color: var(--c-text); }
.prefs-theme:focus-visible { outline: none; box-shadow: var(--ring); }
.prefs-theme.is-on { color: var(--c-primary); background-color: var(--c-surface); box-shadow: var(--shadow-sm); }
@media (prefers-reduced-motion: reduce) { .prefs-pop-enter-active, .prefs-pop-leave-active, .prefs-check { transition: none; } }
</style>
