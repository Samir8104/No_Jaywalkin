using System.Collections;
using UnityEngine;

public class MusicController : MonoBehaviour
{
    [SerializeField] AudioClip[] soundtracks;
    private AudioClip lastClip;
    [SerializeField] AudioSource source;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        source.clip = soundtracks[0];
        source.Play();
        lastClip = source.clip;
        StartCoroutine(WaitForAudioEnd(soundtracks[0].length));

    }

    // Update is called once per frame
    void Update()
    {
        
    }

    private IEnumerator WaitForAudioEnd(float duration)
    {
        yield return new WaitForSeconds(duration);
        GetNewSong();
    }

    private void GetNewSong()
    {
        while(lastClip == source.clip)
        {
            int randomClip = Random.Range(0, soundtracks.Length);
            source.clip = soundtracks[randomClip];
        }
        source.Play();
        lastClip = source.clip;
        StartCoroutine(WaitForAudioEnd(lastClip.length));


    }
}
