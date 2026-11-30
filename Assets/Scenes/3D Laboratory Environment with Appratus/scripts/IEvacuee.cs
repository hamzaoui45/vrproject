// Personne à compter au point de rassemblement (technicien, collègue...)
public interface IEvacuee
{
    string DisplayName { get; }
    bool MustEvacuate { get; }   // doit-elle être dehors pour l'appel ?
    bool IsSafe { get; }         // est-elle arrivée à la sortie ?
}
