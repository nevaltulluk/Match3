namespace Code
{
    // The three scenes in the build, named once so a typo is a compile error rather than a load
    // that silently does nothing.
    public static class Scenes
    {
        public const string Init = "InitScene";
        public const string Main = "MainScene";
        public const string Game = "GameScene";
    }
}
