# Commande Entreprise – Groupe 25

Sonification de mouvements de Tai Chi / Kung Fu captés en motion capture (OptiTrack), dans Unity.
Un personnage rejoue les captures dans un décor de palais coréen (Geunjeongjeon) et chaque partie du corps pilote un son : volume, hauteur ou filtre selon la vitesse et la position des membres.

Projet réalisé à IMT Atlantique dans le cadre du *Projet Commande Entreprise*.

---

## Prérequis

- **Unity 6000.6.6f1** (Unity 6), avec le pipeline **URP**
- Unity Hub
- Git (et environ 3 Go d'espace libre pour cloner le dépôt)

## Installation

```bash
git clone https://github.com/viosolin/Commande_entreprise.git
```

1. Ouvrir **Unity Hub** > **Add** > **Add project from disk**.
2. Choisir le dossier `Commande_entreprise/Proj_fin`.
3. Ouvrir le projet avec Unity 6000.6.6f1. La première ouverture prend plusieurs minutes (import des textures du décor).
4. Ouvrir la scène `Assets/Scenes/SampleScene.unity`.

## Lancer une démonstration

1. Ouvrir `SampleScene`.
2. Choisir un mode de sonification dans le menu **Tools > Sonification** (voir ci-dessous).
3. Appuyer sur **Play** : le personnage rejoue la capture et le son suit ses mouvements.

### Changer de capture

1. Ouvrir la fenêtre **Animator** (Window > Animation > Animator) avec le personnage *Kachujin G Rosales* sélectionné.
2. Cliquer sur l'état orange **Test_3_Baptiste**.
3. Dans l'Inspector, champ **Motion** : choisir un autre clip, par exemple `alwena_kungfu`.
4. Appuyer sur **Play**.

> Les menus de sonification calibrent les seuils sur `Test_3_Baptiste.fbx`.

## Modes de sonification

Menu **Tools > Sonification** :

| Sous-menu | Mode | Principe |
|---|---|---|
| **bande son orchestrale** | vitesse | Le volume de chaque instrument suit la vitesse du membre associé |
| | hauteur | La hauteur (pitch) du son suit la position du membre |
| | mixte | Combinaison vitesse + position |
| **bande son kung-fu** | vitesse | Le volume de chaque piste suit la vitesse du membre |
| | hauteur | Le volume suit la hauteur du membre, la note mélodique change avec la position |
| | mixte | Volume par la vitesse, filtre passe-bas et note par la hauteur |

### Répartition des membres

| Membre | Orchestrale | Kung-fu |
|---|---|---|
| Main gauche | Flûte | Note mélodique (gamme pentatonique de la mineur) |
| Main droite | Harpe | Mélodie |
| Pied gauche | Tambour grave | Percussions |
| Pied droit | Basse pizzicato | Basse |
| Bassin | Piano | Nappe (pad) |

Les pistes kung-fu sont des boucles de 9,6 s (100 BPM, la mineur) lancées en synchro.

## Décor

Menu **Tools > Décor** :

- **ajouter le décor** : insère le décor Geunjeongjeon dans la scène ouverte (objet `Decor_Geunjeongjeon`).
- **éclairer la façade** : oriente le soleil pour que la façade du palais soit éclairée.
- **placer le personnage sur l'estrade** : pose le personnage sur l'estrade en pierre devant le palais.

Seule la partie du décor utilisée par `SampleScene` est versionnée (le pack complet fait 4,5 Go).

## Caméra

La caméra (`CameraFaceSuivi` sur *Main Camera*) suit le personnage et reste face à lui.
Pour une caméra fixe : décocher le script `Camera Face Suivi`, placer la vue dans l'onglet Scene, sélectionner *Main Camera* puis **Ctrl+Shift+F** (GameObject > Align With View).

## Organisation du projet

```
Proj_fin/
├── Assets/
│   ├── Scenes/SampleScene.unity        Scène principale
│   ├── Animation/                      Captures (Test_3_Baptiste, Léandre…)
│   │   └── Enregistrement_client/      Captures OptiTrack « alwena » (kung-fu, saut, tai-chi)
│   ├── Audios/                         Sons orchestraux (Flute, Harpe, Piano…)
│   │   └── Kungfu/                     Pistes de la bande son kung-fu
│   ├── GeunjeongjeonComplex/           Décor (palais Geunjeongjeon)
│   ├── Editor/                         Menus Tools > Sonification et Tools > Décor, import des captures
│   ├── MotionSonifier.cs               Sonification orchestrale (vitesse / position des os)
│   ├── HandPositionPitchController.cs  Sonification par la hauteur (pitch)
│   ├── BandeSonKungfu.cs               Sonification de la bande son kung-fu (3 modes)
│   └── CameraFaceSuivi.cs              Caméra qui suit le personnage
└── Sauvegarde_MotionSonifier/          Anciennes versions des scripts et de la scène
```

### Ajouter une nouvelle capture

Déposer le `.fbx` dans `Assets/Animation/Enregistrement_client/` : il est automatiquement importé en **Humanoid**, avec un avatar et l'animation en boucle.

## Équipe

Groupe 25 – IMT Atlantique
CORDIER Leandre, GARNIER Baptiste, MATHOREL Thomas, MARQUES Maria, ROSSET Pierre