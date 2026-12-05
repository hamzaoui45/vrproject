using UnityEngine;

// Modèles détaillés (à la place des formes simples) pour la hotte, la douche oculaire et le tableau électrique.
// On ajoute les vrais éléments d'un équipement de labo : rails de guillotine, robinets de fluides, contrôleur de débit,
// évier, armoires ventilées ; douche oculaire avec palette, caches, arrivée d'eau ; tableau avec porte,
// rangées de disjoncteurs modulaires, appareils de mesure, coupure générale et goulottes.
public static partial class SimulationBuilder
{
    private static Material M(string name, Color c, float smooth = 0.5f, float metal = 0f, Color emission = default) => Kit.Mat(name, c, smooth, metal, emission);

    // ---------- Hotte aspirante ----------
    private static void DetailHood(GameObject hood)
    {
        Material steel = M("Inox", new Color(0.72f, 0.74f, 0.76f), 0.75f, 0.85f);
        Material darkEpoxy = M("Epoxy_Fonce", new Color(0.22f, 0.24f, 0.26f), 0.7f);
        Material blackPlastic = M("Plastique_Noir", new Color(0.08f, 0.08f, 0.09f), 0.4f);
        Material screen = M("Ecran_Debit", new Color(0.05f, 0.12f, 0.08f), 0.9f, 0f, new Color(0.05f, 0.5f, 0.15f));

        // Plan de travail : rebord anti-débordement + évier
        Kit.Box(hood, "Rebord avant", new Vector3(0f, 0.955f, 0.805f), new Vector3(1.5f, 0.03f, 0.025f), darkEpoxy, false);
        Kit.Box(hood, "Rebord G", new Vector3(-0.69f, 0.955f, 0.42f), new Vector3(0.025f, 0.03f, 0.78f), darkEpoxy, false);
        Kit.Box(hood, "Rebord D", new Vector3(0.69f, 0.955f, 0.42f), new Vector3(0.025f, 0.03f, 0.78f), darkEpoxy, false);
        Kit.Prim(hood, "Évier", PrimitiveType.Cylinder, new Vector3(0.52f, 0.942f, 0.17f), new Vector3(0.13f, 0.004f, 0.13f), darkEpoxy, false);
        Kit.Prim(hood, "Bonde", PrimitiveType.Cylinder, new Vector3(0.52f, 0.945f, 0.17f), new Vector3(0.03f, 0.003f, 0.03f), steel, false);
        Kit.Prim(hood, "Col de cygne", PrimitiveType.Cylinder, new Vector3(0.52f, 1.06f, 0.08f), new Vector3(0.018f, 0.12f, 0.018f), steel, false);
        Kit.Box(hood, "Bec", new Vector3(0.52f, 1.175f, 0.12f), new Vector3(0.018f, 0.018f, 0.09f), steel, false);

        // Robinets de fluides sur le montant droit (gaz jaune, air bleu, vide vert)
        Color[] fluidColors = { new Color(0.95f, 0.75f, 0.1f), new Color(0.15f, 0.4f, 0.9f), new Color(0.15f, 0.65f, 0.25f) };
        string[] fluids = { "GAZ", "AIR", "VIDE" };
        for (int i = 0; i < 3; i++)
        {
            float y = 1.08f + i * 0.14f;
            Kit.Prim(hood, "Robinet " + fluids[i], PrimitiveType.Cylinder, new Vector3(0.665f, y, 0.62f), new Vector3(0.03f, 0.03f, 0.03f), steel, false)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Kit.Box(hood, "Manette " + fluids[i], new Vector3(0.635f, y, 0.62f), new Vector3(0.012f, 0.012f, 0.06f), M("Fluide_" + fluids[i], fluidColors[i], 0.5f), false);
            Kit.Label(hood.transform, fluids[i], new Vector3(0.698f, y + 0.045f, 0.62f), new Vector2(0.08f, 0.025f), Color.black, 0.018f)
                .transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        }

        // Prises électriques sur la face avant du montant gauche
        for (int i = 0; i < 2; i++)
        {
            float y = 1.12f + i * 0.13f;
            Kit.Box(hood, "Prise " + (i + 1), new Vector3(-0.725f, y, 0.806f), new Vector3(0.045f, 0.075f, 0.01f), white, false);
            Kit.Prim(hood, "Prise trou " + (i + 1), PrimitiveType.Cylinder, new Vector3(-0.725f, y, 0.812f), new Vector3(0.03f, 0.003f, 0.03f), blackPlastic, false)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        // Contrôleur de débit d'air (affichage vert) sur le montant droit
        Kit.Box(hood, "Contrôleur débit", new Vector3(0.725f, 1.62f, 0.808f), new Vector3(0.05f, 0.16f, 0.012f), blackPlastic, false);
        Kit.Box(hood, "Écran débit", new Vector3(0.725f, 1.66f, 0.815f), new Vector3(0.04f, 0.05f, 0.003f), screen, false);
        Kit.Box(hood, "Voyant débit", new Vector3(0.725f, 1.585f, 0.815f), new Vector3(0.012f, 0.012f, 0.004f), ledGreen, false);
        Kit.Label(hood.transform, "0,5\nm/s", new Vector3(0.725f, 1.66f, 0.818f), new Vector2(0.038f, 0.045f), new Color(0.6f, 1f, 0.65f), 0.014f);

        // Guillotine : rails, cadre et poignée
        Kit.Box(hood, "Rail G", new Vector3(-0.69f, 1.62f, 0.79f), new Vector3(0.02f, 1.36f, 0.025f), steel, false);
        Kit.Box(hood, "Rail D", new Vector3(0.69f, 1.62f, 0.79f), new Vector3(0.02f, 1.36f, 0.025f), steel, false);
        Kit.Box(hood, "Cadre vitre haut", new Vector3(0f, 2.33f, 0.8f), new Vector3(1.4f, 0.03f, 0.03f), steel, false);
        Kit.Box(hood, "Poignée G", new Vector3(-0.35f, 1.875f, 0.83f), new Vector3(0.025f, 0.05f, 0.04f), steel, false);
        Kit.Box(hood, "Poignée D", new Vector3(0.35f, 1.875f, 0.83f), new Vector3(0.025f, 0.05f, 0.04f), steel, false);
        Kit.Box(hood, "Barre poignée", new Vector3(0f, 1.85f, 0.85f), new Vector3(0.74f, 0.022f, 0.022f), steel, false);
        Kit.Label(hood.transform, "HAUTEUR MAX DE TRAVAIL", new Vector3(-0.45f, 1.96f, 0.802f), new Vector2(0.3f, 0.03f), new Color(0.7f, 0.1f, 0.1f), 0.016f);

        // Fentes d'aspiration (déflecteurs) au fond
        foreach (float y in new[] { 0.99f, 2.2f })   // pas au milieu : le protocole y est affiché
            Kit.Box(hood, "Fente " + y, new Vector3(0f, y, 0.062f), new Vector3(1.2f, 0.025f, 0.004f), blackPlastic, false);

        // Meuble bas : poignées, grilles d'aération, étiquettes de stockage
        Kit.Box(hood, "Poignée meuble G", new Vector3(-0.08f, 0.7f, 0.81f), new Vector3(0.015f, 0.12f, 0.02f), steel, false);
        Kit.Box(hood, "Poignée meuble D", new Vector3(0.08f, 0.7f, 0.81f), new Vector3(0.015f, 0.12f, 0.02f), steel, false);
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 4; i++)
                Kit.Box(hood, "Grille " + side + i, new Vector3(side * 0.38f, 0.16f + i * 0.03f, 0.806f), new Vector3(0.25f, 0.008f, 0.005f), blackPlastic, false);
        Kit.Label(hood.transform, "ACIDES", new Vector3(-0.38f, 0.42f, 0.807f), new Vector2(0.3f, 0.06f), new Color(0.6f, 0.1f, 0.1f), 0.04f);
        Kit.Label(hood.transform, "BASES", new Vector3(0.38f, 0.42f, 0.807f), new Vector2(0.3f, 0.06f), new Color(0.1f, 0.2f, 0.6f), 0.04f);
        Kit.Box(hood, "Plinthe", new Vector3(0f, 0.04f, 0.79f), new Vector3(1.48f, 0.08f, 0.03f), blackPlastic, false);

        // Raccord de gaine
        Kit.Prim(hood, "Collier gaine", PrimitiveType.Cylinder, new Vector3(0f, 2.74f, 0.35f), new Vector3(0.38f, 0.04f, 0.38f), steel, false);
    }

    // ---------- Douche oculaire ----------
    private static void DetailEyewash(GameObject station)
    {
        Material steel = M("Inox", new Color(0.72f, 0.74f, 0.76f), 0.75f, 0.85f);
        Material green = M("Vert_Securite", new Color(0.1f, 0.6f, 0.3f), 0.5f);
        Material yellow = M("Jaune_Securite", new Color(0.98f, 0.8f, 0.1f), 0.5f);
        Material bowlInside = M("Vasque_Interieur", new Color(0.85f, 0.88f, 0.9f), 0.85f);

        Kit.Prim(station, "Embase", PrimitiveType.Cylinder, new Vector3(0f, 0.01f, 0f), new Vector3(0.26f, 0.01f, 0.26f), steel, false);
        Kit.Prim(station, "Bague pied", PrimitiveType.Cylinder, new Vector3(0f, 0.8f, 0f), new Vector3(0.13f, 0.02f, 0.13f), steel, false);
        Kit.Prim(station, "Rebord vasque", PrimitiveType.Cylinder, new Vector3(0f, 1.03f, 0f), new Vector3(0.42f, 0.012f, 0.42f), green, false);
        Kit.Prim(station, "Fond vasque", PrimitiveType.Cylinder, new Vector3(0f, 1.035f, 0f), new Vector3(0.36f, 0.008f, 0.36f), bowlInside, false);
        Kit.Prim(station, "Bonde", PrimitiveType.Cylinder, new Vector3(0f, 1.04f, 0f), new Vector3(0.05f, 0.004f, 0.05f), steel, false);
        // Caches anti-poussière jaunes sur les buses
        Kit.Prim(station, "Cache G", PrimitiveType.Cylinder, new Vector3(-0.07f, 1.1f, 0f), new Vector3(0.06f, 0.008f, 0.06f), yellow, false);
        Kit.Prim(station, "Cache D", PrimitiveType.Cylinder, new Vector3(0.07f, 1.1f, 0f), new Vector3(0.06f, 0.008f, 0.06f), yellow, false);
        // Palette d'activation (on la pousse) + étiquette
        Kit.Box(station, "Bras palette", new Vector3(0.24f, 0.98f, 0f), new Vector3(0.1f, 0.015f, 0.02f), steel, false);
        Kit.Box(station, "Palette", new Vector3(0.31f, 1.02f, 0f), new Vector3(0.02f, 0.12f, 0.12f), green, false);
        Kit.Label(station.transform, "POUSSER", new Vector3(0.322f, 1.02f, 0f), new Vector2(0.1f, 0.03f), Color.white, 0.02f)
            .transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        // Arrivée d'eau depuis le mur + vanne
        Kit.Prim(station, "Arrivée eau", PrimitiveType.Cylinder, new Vector3(0f, 0.6f, -0.17f), new Vector3(0.035f, 0.17f, 0.035f), steel, false)
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Kit.Prim(station, "Vanne", PrimitiveType.Cylinder, new Vector3(0f, 0.6f, -0.12f), new Vector3(0.06f, 0.02f, 0.06f), M("Rouge_Vanne", new Color(0.8f, 0.1f, 0.1f), 0.5f), false)
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        // Étiquette de contrôle hebdomadaire
        Kit.Box(station, "Fiche contrôle", new Vector3(0f, 0.65f, 0.052f), new Vector3(0.07f, 0.1f, 0.003f), yellow, false);
        Kit.Label(station.transform, "Contrôle\nhebdo", new Vector3(0f, 0.65f, 0.055f), new Vector2(0.065f, 0.08f), Color.black, 0.014f);
    }

    // ---------- Tableau électrique ----------
    private static void DetailPowerPanel(GameObject panel)
    {
        Material steel = M("Inox", new Color(0.72f, 0.74f, 0.76f), 0.75f, 0.85f);
        Material grey = M("Gris_Armoire", new Color(0.6f, 0.62f, 0.62f), 0.5f, 0.3f);
        Material blackPlastic = M("Plastique_Noir", new Color(0.08f, 0.08f, 0.09f), 0.4f);
        Material dial = M("Cadran_Blanc", new Color(0.95f, 0.95f, 0.92f), 0.8f);
        Material yellow = M("Jaune_Securite", new Color(0.98f, 0.8f, 0.1f), 0.5f);
        Material red = M("Rouge_Coupure", new Color(0.85f, 0.08f, 0.05f), 0.5f);

        // Cadre de porte (porte ouverte, on voit l'intérieur), charnières, serrure
        Kit.Box(panel, "Cadre haut", new Vector3(0f, 0.69f, 0.245f), new Vector3(1.3f, 0.025f, 0.012f), grey, false);
        Kit.Box(panel, "Cadre bas", new Vector3(0f, -0.69f, 0.245f), new Vector3(1.3f, 0.025f, 0.012f), grey, false);
        Kit.Box(panel, "Cadre G", new Vector3(-0.64f, 0f, 0.245f), new Vector3(0.025f, 1.4f, 0.012f), grey, false);
        Kit.Box(panel, "Cadre D", new Vector3(0.64f, 0f, 0.245f), new Vector3(0.025f, 1.4f, 0.012f), grey, false);
        Kit.Box(panel, "Porte ouverte", new Vector3(-0.66f, 0f, 0.82f), new Vector3(0.02f, 1.38f, 1.15f), M("Armoire_Elec", new Color(0.82f, 0.83f, 0.8f), 0.4f), false);
        for (int i = -1; i <= 1; i += 2)
            Kit.Prim(panel, "Charnière " + i, PrimitiveType.Cylinder, new Vector3(-0.655f, i * 0.5f, 0.25f), new Vector3(0.025f, 0.05f, 0.025f), steel, false);
        Kit.Box(panel, "Serrure", new Vector3(0.6f, 0f, 0.25f), new Vector3(0.03f, 0.08f, 0.02f), blackPlastic, false);

        // Rails DIN avec disjoncteurs modulaires (rangées du bas)
        string[] circuits = { "Couloir", "Accueil", "Vestiaire", "Réserve", "Labo 1", "Labo 2", "Hotte", "Extract.", "Prises", "Secours" };
        for (int row = 0; row < 2; row++)
        {
            float y = -0.32f - row * 0.2f;
            Kit.Box(panel, "Rail DIN " + row, new Vector3(0f, y, 0.243f), new Vector3(1.1f, 0.035f, 0.01f), steel, false);
            for (int i = 0; i < 10; i++)
            {
                float x = -0.45f + i * 0.1f;
                Kit.Box(panel, "Module " + row + i, new Vector3(x, y, 0.255f), new Vector3(0.085f, 0.13f, 0.03f), white, false);
                Kit.Box(panel, "Levier " + row + i, new Vector3(x, y + 0.01f, 0.275f), new Vector3(0.025f, 0.035f, 0.015f), blackPlastic, false);
                if (row == 0) Kit.Label(panel.transform, circuits[i], new Vector3(x, y + 0.085f, 0.244f), new Vector2(0.09f, 0.025f), Color.black, 0.014f);
            }
        }
        // Boîtier de mesure + coupure générale, fixé au mur à côté de l'armoire
        Kit.Box(panel, "Boîtier coupure", new Vector3(0.9f, 0.05f, 0.08f), new Vector3(0.32f, 0.9f, 0.16f), grey, false);
        string[] meters = { "V", "A" };
        for (int i = 0; i < 2; i++)
        {
            Vector3 p = new Vector3(0.9f, 0.37f - i * 0.17f, 0.165f);
            Kit.Box(panel, "Boîtier " + meters[i], p, new Vector3(0.13f, 0.13f, 0.02f), blackPlastic, false);
            Kit.Box(panel, "Cadran " + meters[i], p + new Vector3(0f, 0f, 0.011f), new Vector3(0.1f, 0.1f, 0.004f), dial, false);
            Kit.Box(panel, "Aiguille " + meters[i], p + new Vector3(0.012f, -0.005f, 0.015f), new Vector3(0.004f, 0.06f, 0.002f), red, false)
                .transform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? -25f : 15f);
            Kit.Label(panel.transform, meters[i], p + new Vector3(0f, -0.03f, 0.015f), new Vector2(0.04f, 0.025f), Color.black, 0.02f);
        }
        Kit.Box(panel, "Plaque coupure", new Vector3(0.9f, -0.18f, 0.165f), new Vector3(0.18f, 0.18f, 0.01f), yellow, false);
        Kit.Prim(panel, "Poignée coupure", PrimitiveType.Cylinder, new Vector3(0.9f, -0.18f, 0.185f), new Vector3(0.08f, 0.02f, 0.08f), red, false)
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Kit.Box(panel, "Manette coupure", new Vector3(0.9f, -0.18f, 0.205f), new Vector3(0.12f, 0.028f, 0.028f), red, false);
        Kit.Label(panel.transform, "COUPURE\nGÉNÉRALE", new Vector3(0.9f, -0.33f, 0.166f), new Vector2(0.2f, 0.06f), Color.black, 0.022f);
        // Goulottes vers le plafond + barrette de terre
        for (int i = 0; i < 3; i++)
            Kit.Prim(panel, "Gaine " + (i + 1), PrimitiveType.Cylinder, new Vector3(-0.3f + i * 0.3f, 1.8f, 0.1f), new Vector3(0.05f, 1.1f, 0.05f), grey, false);
        Kit.Box(panel, "Goulotte", new Vector3(0f, 0.74f, 0.1f), new Vector3(1.2f, 0.08f, 0.12f), grey, false);
        Kit.Box(panel, "Barrette terre", new Vector3(0f, -0.62f, 0.245f), new Vector3(0.5f, 0.02f, 0.01f), M("Cuivre", new Color(0.72f, 0.45f, 0.2f), 0.7f, 0.9f), false);
        Kit.Label(panel.transform, "Schéma unifilaire  |  Intervention : personnel habilité B1V", new Vector3(0f, -0.665f, 0.246f), new Vector2(1.1f, 0.025f), Color.black, 0.014f);
    }
}
