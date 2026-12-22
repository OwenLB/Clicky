// L'application Clicky, telle quelle, branchée sur l'agent joué par AgentLink.ts.
import './lang'
import '../src/styles/theme.css'
import '../src/styles/maquette.css'
import './demo.css'
import { createApp } from 'vue'
import App from '../src/App.vue'

// « #dev/perm » : cet écran seul, sans la barre des modules ni les marges de l'iPhone.
if (location.hash.length > 1) document.documentElement.classList.add('only')
createApp(App).mount('#app')
