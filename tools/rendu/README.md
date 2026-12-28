# Images de la page de présentation

Tout ce que montre `site/img/` vient de la vraie application, ou de la scène 3D décrite ici.

| Fichier | Rôle |
| --- | --- |
| `captures.cjs` | écrans entiers (`ecran-*`), extraits lisibles sur mobile (`extrait-*`), pris dans `site/app` |
| `scene.py` | la scène 3D (Blender, moteur Cycles), aux vraies dimensions, de nuit ou de jour. L'écran du téléphone et le visage de la figurine y sont éteints : la page les allume en HTML, à partir des coins écrits dans `reperes.json` (constante `REPERES` de `site/index.html`) |
| `visages.py` | les visages animés de la figurine, tirés des sprites |
| `images.py` | convertit en WebP et range dans `site/img/` |

Il faut Python 3.13, Node.js et Playwright. Depuis ce dossier :

```bash
pip install bpy pillow numpy fonttools brotli
python3 -m http.server 8099 --directory ../../site &
node captures.cjs http://localhost:8099 /tmp/captures
python3 scene.py /tmp/bureau-nuit.png nuit   # quelques minutes par image
python3 scene.py /tmp/bureau-jour.png jour
python3 images.py /tmp/captures /tmp/bureau-nuit.png /tmp/bureau-jour.png
python3 visages.py                                 # les visages de la figurine, et leur table (constante VISAGES)
```

Pour un essai rapide : `python3 scene.py /tmp/essai.png nuit 1000 16`.

L'alerte de surchauffe de l'extrait PC est posée par `captures.cjs` : la démo, elle, ne chauffe jamais.
