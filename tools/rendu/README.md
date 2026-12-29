# Images de la page de présentation

Tout ce que montre `site/img/` vient de la vraie application, ou de la scène 3D décrite ici.

| Fichier | Rôle |
| --- | --- |
| `captures.cjs` | écrans entiers (`ecran-*`), extraits lisibles sur mobile (`extrait-*`), pris dans `site/app` |
| `scene.py` | la scène 3D (Blender, moteur Cycles), aux vraies dimensions, de nuit ou de jour. L'écran du téléphone et le visage de la figurine y sont éteints : la page les allume en HTML, à partir des coins écrits dans `reperes.json`. Chaque tenue de la figurine est ensuite rendue seule, pose par pose, dans son cadre |
| `visages.py` | les visages animés de la figurine, tirés des sprites |
| `images.py` | range les poses sur une planche par thème, convertit en WebP et range dans `site/img/` |

Il faut Python 3.13, Node.js et Playwright. Depuis ce dossier :

```bash
pip install bpy pillow numpy fonttools brotli
python3 -m http.server 8099 --directory ../../site &
node captures.cjs http://localhost:8099 /tmp/captures
python3 scene.py /tmp/nuit/bureau-nuit.png nuit   # une quinzaine de minutes par thème, poses comprises
python3 scene.py /tmp/jour/bureau-jour.png jour
python3 images.py /tmp/captures /tmp/nuit/bureau-nuit.png /tmp/jour/bureau-jour.png   # affiche la constante REPERES de site/index.html
python3 visages.py                                 # les visages de la figurine, et leur table (constante VISAGES)
```

Pour un essai rapide : `python3 scene.py /tmp/essai.png nuit 1000 16`, ou quelques poses seulement : `python3 scene.py /tmp/essai.png nuit 2000 10 music-0,alert-1`.

L'alerte de surchauffe de l'extrait PC est posée par `captures.cjs` : la démo, elle, ne chauffe jamais.
