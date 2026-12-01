using MFR.Core;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>What views need to draw a match: the sim state and smoothed positions (local tick runner or online client).</summary>
    public interface IMatchView
    {
        MatchSim Sim { get; }
        Vector3 PlayerPosition(int index);
        Vector3 BallPosition { get; }
    }
}
