import { createRouter, createWebHashHistory, type RouteLocationNormalized } from "vue-router";
import { routes, publicPages, errorPages } from "@/routes";
import { useSessionStore } from "@/store/session";

const sessionPages = [ "/login", "/logout" ];

export const Router = createRouter({
  history: createWebHashHistory(),
  routes,
});

Router.beforeEach((to, from) => {
  const authRequired = !publicPages.includes(to.path);
  const sessionStore = useSessionStore();

  if (authRequired && !sessionStore.user) {
    sessionStore.lastUrl = getReturnUrl(to);
    return "/login";
  }

  if (sessionStore.user && to.path === "/login") {
    return "/";
  }
  // the page which needs a login is already stored when it redirects here
  const isRedirectedToLogin = to.path === "/login" && !!to.redirectedFrom;
  if (!errorPages.includes(to.path) && !isRedirectedToLogin) {
    sessionStore.lastUrl = getReturnUrl(from);
  }
});

function getReturnUrl(route: RouteLocationNormalized): string {
  return sessionPages.includes(route.path) ? "/" : route.fullPath;
}
