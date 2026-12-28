# Images de la page de présentation

Tout ce que montre `site/img/` vient de la vraie application, ou de la scène 3D décrite ici.

| Fichier | Rôle |
| --- | --- |
| `captures.cjs` | écrans entiers (`ecran-*`), extraits lisibles sur mobile (`extrait-*`) et écran du téléphone 3D, pris dans `site/app` |
| `scene.py` | la scène 3D (Blender, moteur Cycles), aux vraies dimensions, de nuit ou de jour ; le visage de la figurine vient du sprite |
| `images.py` | recadre, convertit en WebP et range dans `site/img/` |

Il faut Python 3.13, Node.js et Playwright. Depuis ce dossier :

```bash
pip install bpy pillow numpy fonttools brotli
python3 -m http.server 8099 --directory ../../site &
node captures.cjs http://localhost:8099 /tmp/captures
python3 scene.py /tmp/captures/telephone.png /tmp/bureau-nuit.png nuit   # quelques minutes par image
python3 scene.py /tmp/captures/telephone.png /tmp/bureau-jour.png jour
python3 images.py /tmp/captures /tmp/bureau-nuit.png /tmp/bureau-jour.png
```

Pour un essai rapide : `python3 scene.py /tmp/captures/telephone.png /tmp/essai.png nuit 1000 16`.

L'alerte de surchauffe de l'extrait PC est posée par `captures.cjs` : la démo, elle, ne chauffe jamais.
