using UnityEngine;

namespace TurnRPG.Network
{
    [System.Serializable]
    public struct MapNodeTypeWeights
    {
        public int Battle;
        public int Rest;
        public int Upgrade;
        public int Event;
    }

    [System.Serializable]
    public struct MapGenerationSettings
    {
        public int MapWidth;
        public int MapHeight;
        public int RandomNodeCount;
        public int MinNodeSpacing;
        public int ExtraLinksPerNode;
        public Vector2 LandCenterNormalized;
        public Vector2 LandRadiusNormalized;
        public float LandNoiseScale;
        public float LandNoiseStrength;
        public MapNodeTypeWeights NodeTypeWeights;

        public static MapGenerationSettings Default => new MapGenerationSettings
        {
            MapWidth = 56,
            MapHeight = 32,
            RandomNodeCount = 16,
            MinNodeSpacing = 5,
            ExtraLinksPerNode = 2,
            LandCenterNormalized = new Vector2(0.52f, 0.52f),
            LandRadiusNormalized = new Vector2(0.43f, 0.38f),
            LandNoiseScale = 0.13f,
            LandNoiseStrength = 0.32f,
            NodeTypeWeights = new MapNodeTypeWeights { Battle = 55, Rest = 10, Upgrade = 15, Event = 20 }
        };
    }
}
