namespace Match3.Sim
{
    // The sim never reads a wall clock. The Unity layer feeds it Time.deltaTime,
    // a solver feeds it a fixed step, so both drive the identical game.
    public interface ISimClock
    {
        float DeltaTime { get; }
    }
}
