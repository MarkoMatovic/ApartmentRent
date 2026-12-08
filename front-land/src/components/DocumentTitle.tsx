import { useEffect } from 'react';
import { useLocation } from 'react-router-dom';
import { useTranslation } from 'react-i18next';

const SITE = 'TuRentaj';

/**
 * Main pages and their title key (common:pageTitle.*). Order matters: the first match wins.
 * Every other page (home included) gets the site's own title.
 */
const PAGES: [RegExp, string][] = [
  [/^\/apartments\/?$/, 'apartments'],
  [/^\/roommates\/?$/, 'roommates'],
  [/^\/pricing/, 'pricing'],
  [/^\/support/, 'support'],
  [/^\/login/, 'login'],
  [/^\/register/, 'register'],
  [/^\/(chat|messages)/, 'messages'],
  [/^\/profile/, 'profile'],
];

/** Detail pages set their own title once the listing has loaded. */
const OWN_TITLE = /^\/(apartments|roommates)\/\d+/;

/**
 * Keeps the browser tab title and the page language (<html lang>) in step with the
 * current page and the chosen language. Renders nothing.
 */
const DocumentTitle: React.FC = () => {
  const { pathname } = useLocation();
  const { t, i18n } = useTranslation('common');

  useEffect(() => {
    document.documentElement.lang = i18n.language?.split('-')[0] || 'sr';
  }, [i18n.language]);

  useEffect(() => {
    if (OWN_TITLE.test(pathname)) return;
    const match = PAGES.find(([pattern]) => pattern.test(pathname));
    document.title = match ? `${t(`pageTitle.${match[1]}`)} | ${SITE}` : t('pageTitle.default');
  }, [pathname, t, i18n.language]);

  return null;
};

export default DocumentTitle;
