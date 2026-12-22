// « ?lang=en » : la démo de la page anglaise. À importer avant l'application, dont les textes de la démo dépendent.
import { lang } from '../src/i18n'

lang.value = new URLSearchParams(location.search).get('lang') === 'en' ? 'en' : 'fr'
