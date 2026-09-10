using Code.ServiceLocator;

namespace Code.Containers
{
    public class MenuContainer : Container
    {
        public static MenuContainer Instance;

        protected override void Awake()
        {
            base.Awake();
            Instance = this;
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
