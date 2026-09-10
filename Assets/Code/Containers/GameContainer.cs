using Code.ServiceLocator;

namespace Code.Containers
{
    public class GameContainer : Container
    {
        public static GameContainer Instance;

        protected override void Awake()
        {
            base.Awake();
            Instance = this;

            // TODO: show game end popup using RemoteConfigService.GetGameEndPopupVariant() (A = Continue, B = Play Again + Home)
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
