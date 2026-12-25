// We Who Remain — Unity null helper.
// GetComponent<T>() on an object without T returns Unity's "missing" placeholder in the Editor. It compares equal
// to null with ==, but C#'s ?. doesn't know that and calls straight into it (MissingComponentException; the CI
// robot playtest caught this with Nine's lucky-break sparkle). Real() turns the placeholder into a true null,
// so  GetComponent<Animator>().Real()?.SetTrigger("x")  is safe everywhere.

public static class UnityNull
{
    public static T Real<T>(this T o) where T : UnityEngine.Object => o != null ? o : null;
}
