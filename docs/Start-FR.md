# Prendre en main Relay

Relay permet de déclencher des sons et de transformer votre voix. Pour commencer, un casque suffit. Pour envoyer le résultat à une application de discussion, utilisez Voicemeeter Potato ou un câble audio virtuel.

[Télécharger pour Windows 11 x64](https://github.com/Slulisee/Relay/releases/tag/v0.11.0) · [Manuel en anglais](Handbook.md) · [Accueil](../README.md)

## Installation

1. Dans **Assets**, téléchargez **RelaySetup.exe** et **SHA256SUMS.txt**. Cette préversion est non signée. Ouvrez PowerShell dans le dossier de téléchargement et comparez la valeur de `Get-FileHash .\RelaySetup.exe` à celle du fichier de contrôle.
2. Lancez le programme et choisissez **Installer Relay**. Pour la version portable, extrayez tout le contenu de **Relay-Windows-x64.zip**, puis ouvrez **Relay.exe**. Les deux versions utilisent la bibliothèque `%LOCALAPPDATA%\Relay`.
3. Cliquez sur l’icône des réglages en haut à droite puis sur **Preferences → Appearance & language → Language → Français**. Dans **Préférences → Affichage et langue**, adaptez aussi les couleurs, la taille des pads et les animations. Par défaut, Relay économise de la mémoire en dessinant son interface sans le GPU. Pour activer l’accélération graphique, sélectionnez **Rendu GPU au redémarrage**, quittez Relay depuis la zone de notification et relancez-le.

## Synchroniser les sons courts

Dans **Scènes → Nouvelle scène → Horloge audio**, le moteur audio synchronise les sons, les fondus et les arrêts. Cliquez sur un repère pour le modifier. Dans le champ de départ, utilisez ↑ ou ↓ pour déplacer le son de 1 ms, ou de 10 ms avec Maj. Laissez cette option désactivée pour les fichiers longs, les changements de voix et les sons avec un délai de réutilisation. [Exemple illustré](Scenes.md#keep-short-cues-in-time)

## Écouter au casque

Dans **Réglages audio → Audio Windows**, sélectionnez votre micro et votre casque sous **Écoute · A1**. Laissez **Sortie de diffusion · B1** sur **Pas de sortie · local uniquement**. Cliquez sur **Connecter** en bas. Cliquez sur le casque du pad « Glass ping » pour écouter le son en privé. **Activer local** permet ensuite de jouer directement les pads.

## Envoyer le son à un appel

| Configuration | Dans Relay | Micro dans Discord, OBS ou le jeu |
|---|---|---|
| Voicemeeter Potato | Seul le micro de l’entrée matérielle 1 doit alimenter B1. Le casque est sur A1. Choisissez Potato puis **Connecter**. | **Voicemeeter Out B1** |
| Sans Voicemeeter | Installez séparément [VB-CABLE](https://vb-audio.com/Cable/) si nécessaire. Choisissez Audio Windows, votre micro physique, votre casque et **CABLE Input** comme sortie de diffusion. | **CABLE Output** |

Quittez les appels et arrêtez les diffusions. Laissez la sortie désactivée et cliquez sur **Tester le micro**. Attendez la fin du test avant d’activer la sortie. Observez deux secondes de silence, puis parlez pendant quatre secondes. Sélectionnez **Micro gauche** ou **Micro droit** selon les niveaux, puis **Appliquer**. Pendant un essai privé, choisissez **Activer B1** ou **Diffuser**. Dans **Studio vocal**, essayez **Radio**. Cliquez sur **Naturel** pour retrouver votre voix.

Si les deux canaux portent le même micro, choisissez le canal gauche. En cas d’opposition de phase, gardez un seul canal. Après avoir changé de micro, vérifiez le canal à nouveau. **Vérifier B1** affiche aussi le niveau d’entrée Windows.

**Tout arrêter** interrompt les sons. Le micro peut rester audible. Pour un échange privé, coupez le micro sur le matériel ou sur le bus principal B1 de Potato. Une capture du son du bureau peut inclure les aperçus au casque.

## Clavier dans Relay 0.11.0

Appuyez sur **Ctrl+K**, tapez quelques lettres puis appuyez sur **↓**. **Début** et **Fin** permettent de rejoindre le premier et le dernier pad. Les touches **Page précédente** et **Page suivante** changent de page. Si vous partez du bouton casque, vous restez en préécoute. Si le bouton est entièrement hors de vue, une première pression sur **Entrée** ou **Espace** le fait réapparaître en silence.

Dans une fenêtre basse, faites défiler le formulaire jusqu’à **Enregistrer**. Le **Studio vocal** reste accessible via **…** à côté du nom de la banque. Si un enregistrement échoue, Relay conserve la dernière version enregistrée de vos scènes, listes de lecture et préréglages vocaux.

Si la bibliothèque est verrouillée, patientez un instant et réessayez. Si une prononciation ne peut pas être enregistrée, les deux champs restent remplis tant que le panneau est ouvert. Si l’arrêt de la surveillance d’un dossier échoue, le dossier reste surveillé même après un autre enregistrement.

## Raccourcis sur le téléphone

Après le jumelage, touchez **Raccourcis**. Choisissez jusqu’à six sons et touchez **Valider**. La sélection est silencieuse et fonctionne même si la sortie est désactivée. Le crayon permet de remplacer un son. **Tous les sons** ouvre la bibliothèque. La déconnexion ou le rechargement efface la sélection.

## Relay 0.9.9

Dans le **Labo vocal**, choisissez un enregistrement et modifiez la hauteur. Le premier rendu utilise l’effet du direct. La piste traitée inclut le rack activé pour les autres voix. Pour enregistrer un extrait hors ligne sans le rack, activez **Hauteur détaillée** et relancez le rendu.

## Piloter une liste depuis le téléphone

Démarrez la liste sur le PC. Le téléphone montre le titre en cours et le suivant. **Passer** avance au prochain titre. **Finir** lance la conclusion ou termine la liste si elle n’en a pas. **Arrêter** sous les titres arrête uniquement la liste. **Casque seul** indique une écoute locale. Pour envoyer le son vers B1, vérifiez que le téléphone affiche **B1 actif**.

## Relay 0.9.8

Ouvrez **Diagnostic audio → Réponse des pads**. Relay mesure le temps entre la commande sur le PC et le premier bloc audio calculé. Après 20 départs directs, le p95 porte sur les 100 derniers départs au maximum. Utilisez **Réinitialiser les mesures des pads** pour comparer. La préécoute, le réseau, le matériel et le chat sont exclus. Si vous modifiez un pad pendant le chargement, appuyez à nouveau pour jouer la nouvelle version.

## Relay 0.9.7

En cas d’erreur, ouvrez **Vérifier l’import**. Le dossier affiché sous le nom distingue deux fichiers de même nom. La flèche circulaire relance une ligne et la loupe permet de choisir un autre fichier. **Réessayer tout** traite uniquement les éléments en échec. Les sons déjà importés sont conservés.

## Relay 0.9.6

Glissez vos fichiers WAV, AIFF, MP3, FLAC, Ogg Vorbis ou Opus sur le tableau. Ces formats et la préécoute Opus fonctionnent sans FFmpeg. Pour les vidéos, FFmpeg reste utile. Si un ancien MP3 démarre en retard, importez à nouveau l’original et comparez les deux sons au casque. Les sons déjà enregistrés restent intacts.

## Relay 0.9.5

Avant de lancer l’installation, ferme la fenêtre avec **Annuler** ou **Échap**. Avant de modifier le format de la bibliothèque, Relay copie la base de données dans `Backups`. Sauvegarde les fichiers audio séparément.

## Relay 0.9.4 · Relancer la voix

**Micro coupé** signifie que Relay retient votre voix. Les sons peuvent rester audibles. Patientez un instant. Si la voix ne revient pas, choisissez **Relancer la voix** dans le studio vocal ou sélectionnez à nouveau la voix sur le téléphone. Choisissez **Clean** uniquement pour diffuser votre voix naturelle.

## Relay 0.9.3 · Test audio

Après connexion, ouvrez **F1 → Test audio**. Quittez les appels, laissez la sortie désactivée et baissez le volume du casque. **Tester le casque** joue trois sons discrets dans le retour uniquement, de gauche à droite en passant par le centre. Potato peut encore envoyer le micro brut à B1.

Choisissez **Tester le micro**. Gardez le silence deux secondes, puis parlez quatre secondes. Si le résultat correspond à votre entrée, choisissez **Utiliser le micro gauche** ou **Utiliser le micro droit**. La sortie reste désactivée. En cas de doute ou après un changement de périphérique, recommencez. Relay ne conserve aucun enregistrement de voix pendant ce test.

## Relay 0.9.2 · Mes timbres

1. Laissez la diffusion désactivée. Ouvrez **Studio vocal → Mes timbres**. Le profil actif de **Mon timbre** apparaît en haut. Pour conserver un profil non enregistré, choisissez **Enregistrer une copie**, donnez-lui un nom et cliquez sur **Enregistrer**.
2. Choisissez **Entraîner mon timbre**. Préparez deux enregistrements distincts de la même phrase, de 3 à 120 secondes chacun. Utilisez votre propre voix et une référence que vous avez le droit d’utiliser. Cliquez sur **Entraîner en local**. Si vous avez déjà un fichier `.rvcprofile`, choisissez **Importer un profil**. Ces deux opérations remplacent le profil actif. Enregistrez une copie du résultat.
3. Connectez votre casque comme sortie d’écoute. Sélectionnez un timbre enregistré et cliquez sur **Écouter**. Recherchez un pad contenant de 0,4 à 60 secondes de parole par nom ou par `#ID`. Sélectionnez-le et cliquez sur **Écouter**, puis sur **Arrêter l’écoute**. Le profil actif reste inchangé.
4. **Activer** choisit le profil de **Mon timbre** et laisse la diffusion désactivée. Si vous diffusez déjà, **En direct** vous demande de confirmer le changement de voix que les autres entendront. Vérifiez la voix après le changement. **Exporter** enregistre la copie sélectionnée dans un fichier. **Retirer** supprime uniquement la copie enregistrée après confirmation.

[Guide illustré en anglais](Handbook.md#my-timbres)

## Télécommande mobile

Cette option est désactivée au démarrage. Utilisez uniquement un réseau privé de confiance. Le téléphone en Wi-Fi et le PC en Wi-Fi ou Ethernet doivent être sur le même sous-réseau IPv4. Les essais ont été réalisés en simulation. Aucun appareil Android ou iOS physique n’a encore été testé.

1. Laissez la diffusion désactivée. Sur le PC, ouvrez **Préférences → Télécommande → Associer un téléphone** ou cliquez sur l’icône du téléphone en haut. Choisissez l’adresse du PC sur ce réseau, puis **Démarrer l’association**. Relay utilise le port TCP local **47633** en HTTPS pour cette session et laisse le pare-feu inchangé. N’exposez jamais ce port à Internet.
2. Scannez le code QR sur votre PC ou saisissez l’adresse HTTPS dans le navigateur du téléphone. Relay crée un certificat TLS autosigné pour chaque session. Dans les détails du certificat du navigateur, comparez **les 64 caractères de l’empreinte SHA-256** aux deux lignes affichées sur le PC. **Si la vérification est impossible, si le navigateur bloque la connexion ou si un caractère diffère, choisissez Annuler l’association.** N’installez aucun certificat racine et gardez les protections activées.
3. Si tout correspond, cliquez sur **Afficher le code** sur le PC. Saisissez les huit chiffres sur le téléphone et touchez **Connecter**. Au bout de deux minutes ou de cinq tentatives erronées, recommencez l’association. Gardez ce code hors des diffusions et des partages d’écran.
4. Le téléphone peut lire les noms des pads et les rechercher. Une fois la diffusion activée, vous pouvez lancer des sons et changer de voix si le canal du micro est confirmé. En mode « Pads seuls », la sélection de voix est désactivée. **Tout arrêter** interrompt les sons. **Couper** met la sortie de Relay en sourdine. Seul le PC peut activer la diffusion ou rétablir le son.

Un seul téléphone a accès à la session. Choisissez **Révoquer l’accès** sur le PC pour y mettre fin. Fermer le panneau laisse la connexion ouverte. L’accès expire après deux minutes sans contact, au bout de huit heures au maximum ou à la fermeture de Relay.

Pour le navigateur du PC, Stream Deck ou Android par USB, utilisez séparément **Télécommande → Ce PC et USB → Démarrer la passerelle**. Cette passerelle locale utilise le port **47632** et son propre jeton de session. **Arrêter la passerelle** laisse la session Wi-Fi ouverte. [Association illustrée](Handbook.md#phone-remote) · [Guide USB en anglais](Remote.md)

## Reprendre après une fermeture inattendue

**Coupez d’abord le micro sur l’appareil.** Quittez les appels et arrêtez les diffusions. Si le moteur audio s’arrête aussi ou si Potato redémarre, le son d’origine du micro peut revenir sur B1.

Si vous utilisiez Potato avec la sortie B1, le mode pads seuls ou l’option **Appli muette** activée, le moteur de Relay maintient B1 en sourdine tant qu’il fonctionne et reçoit un signal audio valide de Potato.

1. Rouvrez la même copie de Relay. Choisissez **Réglages audio → Récupérer en sourdine**. En cas d’échec, vérifiez le micro d’origine sur la tranche 1, l’affectation à B1 et le casque sur A1. Gardez le micro physique coupé et réessayez.
2. Pour fermer la connexion, choisissez **Réglages audio → Déconnecter** et confirmez. Cette option reste disponible même si la vérification du routage échoue. Le micro d’origine peut redevenir audible immédiatement.
3. Après la récupération, vérifiez que l’option **Appli muette** reste active. Dès que vous réactivez le son, votre voix peut revenir sur B1. Vérifiez le canal en privé, puis choisissez **Activer B1** pour reprendre les pads et les effets en direct.

Si la sortie B1 de Relay était désactivée et que l’appli était audible, Relay se déconnecte. Avec **Audio Windows**, Relay ferme les flux audio. Vérifiez les périphériques et choisissez **Connecter**. [Guide complet en anglais](Handbook.md#recover-after-a-desktop-crash)

## Relay 0.9.0 · Garder les dernières secondes d’une appli

1. Connectez Relay à **Audio Windows** ou à **Voicemeeter Potato**. Vous pouvez laisser la diffusion coupée. Choisissez **Capture → Micro → Rappel instantané → Non**.
2. Ouvrez **Replay d’appli → Choisir une appli…**. Vérifiez le nom et le numéro du processus (PID). La capture inclut aussi ses processus enfants. Dans un navigateur, elle peut couvrir plusieurs onglets.
3. Choisissez **5 s**, **15 s** ou **30 s**, puis **Démarrer le replay**. Relay conserve les dernières secondes en mémoire, même après la fermeture du panneau.
4. Cliquez sur l’icône rouge de capture ou faites un clic droit sur l’icône Relay dans la zone de notification. **Arrêter et revoir** ouvre la prise. Cliquez sur **Garder la sélection** pour créer un pad. **Arrêter et effacer** supprime la prise.

Pendant le **Replay d’appli**, le raccourci **Garder l’audio récent** arrête la capture et ouvre la prise pour vérification. Pour le rappel du micro, le raccourci suit le réglage **Vérifier avant d’enregistrer**.

Pour une prise unique, choisissez **Appli → Capturer l’appli**. Le replay reste désactivé au redémarrage de Relay.

## Relay 0.8.9 · Partager uniquement les extraits choisis

1. Dans le menu du tableau ou d’un seul pad, choisissez **Exporter un pack…**. Pour plusieurs pads, sélectionnez-les avec Ctrl+clic puis choisissez **Modifier → Exporter un pack…**.
2. Relay sélectionne **Copie à partager** par défaut. Le pack contient chaque extrait monté une seule fois, sans transcriptions, étiquettes ni actions associées. Les pads s’appellent `Sound 001`, `Sound 002`, etc. Activez **Conserver les noms** pour garder les noms d’origine.
3. Cliquez sur l’icône du casque pour écouter chaque extrait, puis sur **Enregistrer la copie…**.

Le **Pack modifiable** contient les enregistrements complets, y compris les passages coupés, ainsi que les noms d’origine, les transcriptions et les étiquettes. Les packs créés avec la version 0.8.8 contiennent aussi les enregistrements complets.

Pour des coupes très fines, la version 0.8.8 pouvait enregistrer dans le WAV un extrait précédent ou l’enregistrement entier. La version 0.8.9 respecte les limites actuelles et refuse les extraits vides. Avant de partager un ancien WAV, exportez-le à nouveau et écoutez-le.

## Relay 0.8.8 · Utiliser les pads avec le micro coupé dans Potato

1. **Écouter au casque.** Dans Potato, coupez uniquement la tranche 1 du micro. Conservez son affectation à B1 et laissez les sorties principales A1 et B1 actives. Quand Relay affiche **Tranche micro coupée**, cliquez sur le casque d’un pad. Le son passe sur A1 sans être envoyé à B1.
2. **Autoriser l’envoi vers B1.** La première fois, cliquez sur **Écoute seule** pour ouvrir **Réglages audio**. Sous **Voicemeeter Potato**, cochez **Pads si la tranche 1 est coupée** et confirmez. Cette autorisation seule ne déclenche aucune diffusion.
3. **Envoyer des sons.** Dans la fenêtre principale, cliquez sur **Activer les pads**. Dès que **B1 · Pads seuls** apparaît, appuyez sur le pad voulu. Les sons précédents ne reprennent pas. Les changements de voix et les scènes restent désactivés.
4. **Revenir au micro.** Cliquez sur **Couper les pads** et attendez que Relay affiche **Appli muette**. Quand vous souhaitez reparler, réactivez la tranche 1 dans Potato, puis cliquez sur **Réactiver** dans Relay. Votre voix naturelle peut déjà passer sur B1. Pour utiliser les pads et les effets vocaux, cliquez à nouveau sur **Activer B1**.

Relay détecte les changements à la vérification suivante. Si la liaison audio s’interrompt, votre micro peut redevenir audible sur B1. Pour parler en privé, coupez le micro sur l’appareil lui-même. Couper la sortie principale B1 de Potato coupe aussi les pads.

## Arrêter les sons et couper le micro

Activez les raccourcis globaux dans le panneau des raccourcis. **Ctrl+Maj+F10** arrête les sons sans changer la voix sélectionnée. **Ctrl+Maj+F11** coupe la sortie. Attendez la confirmation avant d’appuyer de nouveau. Les pads restent désactivés à la réouverture du micro. Ces deux raccourcis clavier globaux fonctionnent même si l’éditeur est occupé.

Un nouveau son ne reprend plus le numéro d’un pad supprimé. Après une mise à jour, vérifiez les sons manquants dans les scènes et les boutons externes, notamment ceux du Stream Deck.

## Raccourcis et dépannage

- **Ctrl+K** lance la recherche. Choisissez un pad avec les flèches. **Espace** permet une écoute privée et **Entrée** déclenche le son si la sortie est activée.
- **F2** ouvre l’éditeur. **Ctrl+M** bascule en mode compact.
- En cas d’écho, désactivez **Retour** ou l’écoute directe de l’interface audio. L’erreur `0x8889000A` peut indiquer qu’un autre programme utilise le casque en mode exclusif.
- Avant une mise à jour, quittez Relay depuis la zone de notification et sauvegardez votre bibliothèque. La désinstallation via Windows conserve les fichiers personnels.


## Relay 0.3

Utilise **F1 → Rechercher dans le guide** hors ligne. **Ctrl+J** ouvre la lecture en cours. Dans le menu du pad, [Clip Studio](ClipStudio.md) prépare une copie. Compare deux chaînes dans le [rack vocal](Rack.md). Les boutons 4 et 5 de la souris sont disponibles dans les raccourcis. Windows réserve F12. Après mise à jour, choisis par exemple **Ctrl+Maj+F9** pour retrouver la voix naturelle.

## Relay 0.2

**Vérifier B1** affiche les sessions actives sans émettre de son. **Bibliothèque** permet d’enregistrer des recherches, de surveiller des dossiers et de créer une sauvegarde ZIP privée. Avec **Labo vocal**, comparez un enregistrement avant de le diffuser.

**Référence vocale** mesure le niveau du micro pendant dix secondes. Enregistrez la référence pour adapter les pads à votre voix. Faites cet essai en privé.

## Relay 0.4

Le **Diagnostic audio** affiche les niveaux et les temps de traitement. Laissez la diffusion coupée pour cet essai. Dans le menu d’un son, choisissez **Séparation de pistes** pour isoler les percussions sans téléchargement. Dans le studio vocal, le **Test d’écoute** compare vos enregistrements à l’aveugle.

## Relay 0.5

Ouvrez **Test du mix** dans les réglages audio. **Mix Relay** enregistre la voix et les sons avant le fader de sortie. Avec Potato, **Réception B1** vérifie aussi le signal reçu par Windows. Quittez les appels avant le test. Coupez la diffusion avant d’écouter. Aucun son n’est ajouté à la bibliothèque.

## Relay 0.6

Sélectionnez plusieurs sons et ouvrez **Modifier → Égaliser les niveaux**. Désactivez la diffusion et choisissez **Analyser les sons**. Comparez A et B au casque. Décochez les changements à ignorer avant de cliquer sur **Appliquer les gains**. Ctrl+Z annule le réglage de tout le lot.

## Voix, enregistrement et sauvegarde

- Quittez les appels, branchez votre casque, sélectionnez le canal du micro et laissez la sortie désactivée. Dans **Studio vocal → Essayer ma voix**, choisissez **Enregistrer 3 secondes**. Écoutez la même phrase avec plusieurs voix. Fermer le panneau efface la prise. Potato peut toujours transmettre le micro d’origine à B1.
- Dans **Capture → Micro** ou **Capture → Appli**, activez **Vérifier avant d’enregistrer**. Ajustez les limites et cliquez sur **Garder la sélection**.
- Des sons manquent ? Dans **Bibliothèque → Récupérer les sons**, choisissez une sauvegarde ou un pack. Relay ne copie que les fichiers manquants qui correspondent exactement. Vos réglages restent intacts.

## Annonces dans une scène

Lancez une boucle avec **Lire un son**. Choisissez **Fondu**, le même son, 50 % et 350 ms. Sous **Lire un son → Utiliser un modèle vocal**, remplissez les champs puis cliquez sur **Écouter**. **Ajouter la réplique** enregistre aussi un son avec le texte complété. Enregistrez la scène séparément. Un second fondu à 100 % rétablit le volume initial.

## Changer de voix et préparer les sons

- Dans **Studio vocal**, activez **Maintenir pour parler**. Maintenez une voix avec la souris, Espace ou Entrée. Relâchez pour retrouver la voix précédente.
- Si le début du son est coupé dans le chat, ouvrez **Préférences → Appuyer pour parler**. Essayez un délai de 150 ms. Exercez-vous avec Espace, sortie coupée. Dans le jeu, utilisez votre propre touche de parole.
- Dans une scène ou une liste enregistrée, choisissez **Vérifier les sons**, puis **Garder prêt** pour ajouter les variantes et les sons de fin.

## Garder un son prêt

Dans le menu **…** d’un son, choisissez **Garder prêt**. Ouvrez **Bibliothèque → Sons prêts** pour vérifier la liste. Un point plein indique que le début est en mémoire. Pour un son long, Relay lit la suite depuis le disque. La croix retire le son de cette liste et le conserve dans la bibliothèque.

## Nouveautés de Relay 0.8

- Enregistrez une scène et une phrase dans **Essayer ma voix**, sortie désactivée. Ouvrez **Mix de scène** et choisissez **Écouter la scène**. Pour une scène maintenue, réglez **Relâcher à** afin de tester le son final.
- **Choix aléatoire** sélectionne un son parmi deux à douze. **Afficher un message** vous montre un rappel dans Relay au moment choisi.
- Dans **Diagnostic audio**, activez **Garder les crêtes 1 s** pour repérer les sons très courts.

## Nouveautés de Relay 0.7

- Appuyez sur F2 sur un son. Comparez l’original à **B · Modifié** au casque à volume égal.
- Ouvrez **Diagnostic audio → Niveaux du mixeur** pour voir les niveaux du micro, des boutons, du mixage et du casque.
- Dans une scène, activez **Maintenir** puis choisissez **Son au relâchement**. L’arrêt ou la coupure du son annule ce dernier effet.
- Dans **Raccourcis**, associez un jeu à un tableau. **Pause pour les profils d’appli** suspend les tâches de fond pendant que le jeu est au premier plan.
