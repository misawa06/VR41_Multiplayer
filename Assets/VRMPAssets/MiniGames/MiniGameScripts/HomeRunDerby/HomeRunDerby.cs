
using UnityEngine;

namespace XRMultiplayer.MiniGames
{
    public class HomeRunDerbyGame : MiniGameBase
    {
        public override void SetupGame()
        {
            base.SetupGame();

            Debug.Log("ホームランダービー：ゲーム準備");
        }

        public override void StartGame()
        {
            base.StartGame();

            Debug.Log("ホームランダービー：ゲーム開始");
        }

        public override void FinishGame(bool submitScore = true)
        {
            base.FinishGame(submitScore);

            Debug.Log("ホームランダービー：ゲーム終了");
        }
    }
}
