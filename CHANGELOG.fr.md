# Changelog

Notes de version pour les joueurs, en français : les mêmes entrées que CHANGELOG.md, sous les mêmes titres de version. Un titre en gras, deux-points, une phrase, puis le nom de la section de configuration entre parenthèses. Dans une version, le plus important d'abord.

## 1.2.1

- **Le rangement rapide attend le coffre** : au lieu d'un faux « Utilisé par quelqu'un d'autre », par exemple juste après un portail, l'objet attend dans sa case, grisé, et part tout seul dès que le jeu vous confie le coffre, dans les 15 secondes ; un nouveau Ctrl + clic annule (QuickStash).
- **« Utilisé par quelqu'un d'autre » seulement quand c'est vrai** : fabriquer, construire ou alimenter un feu depuis un coffre que le jeu ne vous a pas encore confié indique maintenant que le coffre est en cours de synchronisation (CraftFromChests).

## 1.2.0

- **Coffres plus sûrs à plusieurs** : quand quelqu'un d'autre vient de modifier un coffre, son contenu à jour est maintenant lu avant d'y prendre, d'y ranger ou de l'ouvrir, alors que des objets pouvaient jusque-là être perdus ou dupliqués (CraftFromChests, QuickStash).
- **Plus rien de fabriqué gratuitement** : si un ingrédient a quitté les coffres au moment de fabriquer l'objet ou de poser la pièce, l'action est annulée et rien n'est dépensé (CraftFromChests).
- **Plus léger dans les grandes bases** : chercher les coffres proches et compter leur contenu ne passe plus en revue toutes les pièces construites deux fois par seconde, ce qui pouvait causer de petites saccades (CraftFromChests).
- **Plus de taches devant les lumières vives** : les taches qui apparaissaient à l'écran devant le soleil ou un feu, comme sur un objectif d'appareil photo sale, ont disparu, et le halo autour des lumières reste (CleanLens).
- **Coffres au trésor et oblitérateur laissés tranquilles** : les ingrédients ne sont plus pris dans les coffres trouvés dans le monde ni dans un oblitérateur, et le rangement rapide n'y met plus rien (CraftFromChests, QuickStash).
- **Les invocations des autres vous laissent passer aussi** : celles du Mande-esprits des autres joueurs s'écartent quand vous leur rentrez dedans, et vous traversez celle qui vous barre encore le passage, comme pour les vôtres (SpiritCaller).
- **Fini les faux « Utilisé par quelqu'un d'autre » sur les coffres lointains** : les coffres trop éloignés pour que le jeu vous laisse y prendre des objets ne sont plus comptés, même avec un autre joueur à côté, au lieu de bloquer la plantation, la construction ou la fabrication (CraftFromChests).
- **Recettes à un ingrédient au choix** : le bouton Créer ne s'allume plus quand seuls les coffres en contiennent un, car ces recettes n'utilisent que ce que vous portez (CraftFromChests).

## 1.1.0

- **Invocations du Mande-esprits mieux élevées** : bâton en main, X renvoie celle de vos invocations que vous visez, et elles s'arrêtent désormais à 3 m de vous, s'écartent quand vous leur rentrez dedans et ne vous barrent plus le passage (SpiritCaller).
- **Vignes vertes réparées** : les vignes qu'un bug du jeu rendait invisibles, et qui le ralentissaient à chaque image, réapparaissent sur les murs, et les nouvelles pousses ne sont plus perdues (MissingPrefabs).
- **Établis sans erreurs** : sélectionner une recette qui accepte un ingrédient au choix parmi plusieurs, sans en avoir aucun sur vous, n'entraîne plus une erreur à chaque image (CraftFromChests).
- **Notes de mise à jour plus nettes** : chaque note de la fenêtre de mise à jour commence par une majuscule (Updater).

## 1.0.1

- **Première version** : toutes les fonctionnalités décrites dans le README, chacune avec sa propre section dans le fichier de configuration.
- **Mises à jour plus sûres** : une nouvelle version qui ne démarre pas laisse la place à la précédente jusqu'à la sortie d'une version corrigée, et un téléchargement qui ne reçoit plus rien abandonne au bout d'une minute au lieu de laisser sa fenêtre ouverte indéfiniment (Updater).
