namespace Lullbreakers.Engine
{
    /// <summary>La cible d'une carte vue par les effets d'un champion : son uid, si elle prévoit d'attaquer, et l'ennemi du moteur (null pour le bot).</summary>
    public sealed class FxTarget
    {
        public string Uid;
        public bool Attacks;
        public Enemy Enemy;

        public static FxTarget Of(Enemy enemy) => enemy == null ? null : new FxTarget
        {
            Uid = enemy.Uid, Enemy = enemy,
            Attacks = enemy.Intent.Kind == IntentKind.Attack || enemy.Intent.Kind == IntentKind.AttackBrace,
        };
    }
}
