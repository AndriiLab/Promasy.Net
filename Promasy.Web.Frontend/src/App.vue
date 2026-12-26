<template>
  <Toast/>
  <router-view v-if="isSessionReady"></router-view>
</template>

<script lang="ts" setup>
import { setPrimeVueLocale } from "@/i18n";
import { usePrimeVue } from "primevue/config";
import { onMounted, ref } from "vue";
import Toast from "primevue/toast";
import { initStores } from "./store";
import { useSessionStore } from "./store/session";
import { isTokenExpired } from "./utils/token-utils";
import LocalStore, { keys } from "./services/local-store";
import { useI18n } from "vue-i18n";
import { useRouter } from "vue-router";

initStores();

const sessionStore = useSessionStore();
const { locale } = useI18n();
const primeVue = usePrimeVue();
const router = useRouter();
// pages read the permissions while rendering, so they wait until the stored session is restored
const isSessionReady = ref(false);

initLocale();
initDarkMode();
onMounted(async () => {
  try {
    await initUserAsync();
  } finally {
    isSessionReady.value = true;
  }
});

function initDarkMode() {
  applyDarkMode(sessionStore.darkMode);
  sessionStore.$subscribe((mutation, state) => {
    applyDarkMode(state.darkMode);
  });
}

function applyDarkMode(isDark: boolean) {
  if (isDark) {
    document.documentElement.classList.add("app-dark");
  } else {
    document.documentElement.classList.remove("app-dark");
  }
}

function initLocale() {
  locale.value = sessionStore.locale;
  setPrimeVueLocale(primeVue, locale.value);
  sessionStore.$subscribe((mutation, state) => {
    if (state.locale !== locale.value) {
      locale.value = state.locale;
      setPrimeVueLocale(primeVue, locale.value);
    }
  });
}

async function initUserAsync() {
  const token = LocalStore.get(keys.token);
  if (token) {
    sessionStore.loginWithToken(token);
    if (isTokenExpired(token)) {
      await sessionStore.refreshTokenAsync();
      if (!sessionStore.user) {
        await router.push({ name: "Login" });
      }
    } else {
      await sessionStore.loadPermissionsAsync();
    }
  }
}
</script>