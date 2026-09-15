namespace Match3.Core
{
    public interface IRandomSource
    {
        int Next(int maxExclusive);
    }
}
