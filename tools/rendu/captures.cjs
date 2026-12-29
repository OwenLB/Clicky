// Les images de la page de présentation, prises dans la démo (site/app). Voir README.md.
//   node captures.cjs <adresse de site/> <dossier de sortie>
const { chromium } = require('playwright')
const { mkdirSync } = require('node:fs')
const [base, out] = process.argv.slice(2)
mkdirSync(out, { recursive: true })

const SCREENS = ['dev/perm', 'dev/ask', 'dev/session', 'discord/voice', 'discord/sounds', 'music/now', 'game/match', 'deep/timer', 'pc/overview', 'pc/cooling', 'home/main', 'home/agenda', 'home/tasks']

// Extraits : les vrais éléments de l'écran, remis en page sur 400 px pour rester lisibles sur un téléphone.
const COMMON = `
  .hd,.dots,.clicky,.k.m{display:none!important}
  .stagewrap,.scr{width:400px!important;height:auto!important;overflow:visible!important;transform:none!important}
  .scr{position:relative!important;display:flex;flex-direction:column;padding:12px;gap:8px;box-sizing:border-box}
  .app,.stagebox{display:block!important;height:auto!important}
  .page{position:relative!important;inset:auto!important;display:flex;flex-direction:column;gap:8px}
  .page>*{position:relative!important;left:0!important;top:0!important;width:100%!important;box-sizing:border-box}
  .kb{position:static!important;height:auto!important;grid-template-columns:1fr 1fr!important}.kb .k{height:60px;font-size:15px}.k i{display:none}`
const PARTS = {
  'dev/perm': { css: `.page>.card:nth-child(n+2){display:none}.page>.card{height:auto!important}.lbl{font-size:11.6px!important;letter-spacing:0!important}.summary{white-space:normal!important;font-size:23px!important}.code{height:auto!important;font-size:16px!important;color:#F0E8D8!important;padding:12px!important}.impact{display:block!important;font-size:15px!important}.card .mu{font-size:13px!important;margin-top:8px!important}` },
  'dev/ask': { css: `.page>.card{height:auto!important}.lbl{font-size:12px!important}.question{font-size:23px!important;line-height:28px!important}.option{padding:11px 14px!important}.name{font-size:17px!important}.desc{font-size:13.5px!important}.foot{display:none}` },
  'dev/done': { css: `.page>.card~.card,.kb{display:none!important}.page>.card{height:auto!important}.lbl{font-size:12px!important}.reply{font-size:19px!important;line-height:27px!important;-webkit-line-clamp:9!important}.page>.chip{align-self:flex-end;width:auto!important;font-size:15px;padding:9px 16px}`,
    // La marque, telle que les autres modules l'affichent, au-dessus de la réponse qu'elle ouvre.
    run: () => {
      const chip = Object.assign(document.createElement('span'), { className: 'pc chip o', innerHTML: '<span>Claude a fini</span>' })
      document.querySelector('.page').prepend(chip)
    } },
  'discord/voice': { css: `.members{height:auto!important}.member .who{font-size:18px}.channel,.count{font-size:14px!important}.k:nth-child(n+3){display:none}` },
  'pc/cooling': {
    css: `.hot{position:static!important;animation:none!important;font-size:15.5px!important}.page>.card:nth-child(2),.kb{display:none!important}.page>.card{height:auto!important}.lbl{font-size:13px}.li{font-size:17px!important}`,
    // La démo ne surchauffe jamais : on pose ici la bannière et la couleur que l'application affiche à 107°.
    run: () => {
      const row = [...document.querySelectorAll('.page .card .li')].find((e) => e.textContent.includes('point chaud'))
      const [, num] = row.children, bar = row.nextElementSibling.firstElementChild
      num.textContent = '107°'
      num.style.color = bar.style.background = '#F84848'
      bar.style.width = '100%'
      const hot = Object.assign(document.createElement('div'), { className: 'hot', textContent: '⚠ GPU point chaud à 107° : risque de bridage' })
      document.querySelector('.page').before(hot)
    },
  },
}

;(async () => {
  const b = await chromium.launch()
  const open = async (size, scale, id) => {
    const p = await b.newPage({ viewport: size, deviceScaleFactor: scale })
    await p.goto(`${base}/app/index.html#${id.replace('done', 'ask')}`)
    await p.waitForTimeout(1500)
    // Claude finit cinq secondes après la réponse à sa question.
    if (id === 'dev/done') { await p.locator('.option').first().click(); await p.locator('.reply').waitFor(); await p.waitForTimeout(3500) }
    return p
  }
  await Promise.all([...SCREENS, 'dev/done'].map(async (id) => {
    const p = await open({ width: 800, height: 480 }, 2, id)
    await p.screenshot({ path: `${out}/${id.replace('/', '-')}.png` })
    await p.close()
  }))
  await Promise.all(Object.entries(PARTS).map(async ([id, { css, run }]) => {
    const p = await open({ width: 400, height: 900 }, 3, id)
    await p.addStyleTag({ content: COMMON + css })
    if (run) await p.evaluate(run)
    await p.waitForTimeout(200)
    await p.locator('.scr').screenshot({ path: `${out}/extrait-${{ 'dev/ask': 'question', 'dev/done': 'fini' }[id] ?? id.split('/')[0]}.png` })
    await p.close()
  }))
  await b.close()
})()
