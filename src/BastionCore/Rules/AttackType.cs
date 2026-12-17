namespace BastionDuel.Core.Rules;

/// <summary>
/// The seven attack types in the damage matrix.
/// "Spells" is triggered spell damage, not the same thing as "Magic"
/// weapon attacks.
/// </summary>
public enum AttackType
{
    Normal,
    Pierce,
    Magic,
    Siege,
    Spells,
    Hero,
    Chaos,
}
