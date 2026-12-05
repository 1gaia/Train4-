using System.Collections.Generic;
using UnityEngine;

namespace LineFour.Oido
{
    public sealed class RouteAudio : MonoBehaviour
    {
        const float AnnouncementDistance = 400f;

        AudioSource ride,voice,rain;
        Line4Drive drive;
        RouteAtmosphere atmosphere;
        readonly Queue<AudioClip> announcements=new Queue<AudioClip>();
        readonly AudioClip[] stations=new AudioClip[51];
        AudioClip closing,welcome,terminal;
        int announcementTarget = -1;
        bool started, announced, viewingStation;
        DoorPhase previous;
        public int SpokenStations {get;private set;}
        string approachStatus;
        internal string ApproachStatus => voice && voice.isPlaying ? approachStatus : null;

        AudioClip StationClip => drive.run.Target == drive.run.EndStation && drive.run.EndStation == stations.Length - 1
            ? terminal : stations[drive.run.Target];

        internal void ResetForRun()
        {
            if (voice) voice.Stop();
            announcements.Clear();
            approachStatus = null;
            previous = DoorPhase.Closed;
            announcementTarget = -1;
            announced = false;
            started = false;
        }

        AudioSource Source(bool loop,float volume)
        {
            var source=gameObject.AddComponent<AudioSource>();
            source.loop=loop;source.volume=volume;source.spatialBlend=0;
            return source;
        }
        void Start()
        {
            drive=GetComponent<Line4Drive>();atmosphere=GetComponent<RouteAtmosphere>();
            for(int i=0;i<stations.Length;i++)stations[i]=Resources.Load<AudioClip>("RouteAudio/Next"+i.ToString("00"));
            closing=Resources.Load<AudioClip>("RouteAudio/Closing");
            welcome=Resources.Load<AudioClip>("RouteAudio/Welcome");
            terminal=Resources.Load<AudioClip>("RouteAudio/Terminal");
            ride=Source(true,0);ride.clip=Resources.Load<AudioClip>("RouteAudio/MetroLoop");ride.Play();
            voice=Source(false,.85f);voice.priority=20;
            rain=Source(true,0);rain.clip=Resources.Load<AudioClip>("RouteAudio/Rain");rain.Play();
        }
        void Update()
        {
            if (viewingStation != drive.ViewingStation)
            {
                viewingStation = drive.ViewingStation;
                if (viewingStation) { voice.Pause(); ride.Pause(); rain.Pause(); }
                else { voice.UnPause(); ride.UnPause(); rain.UnPause(); }
            }
            if (viewingStation) return;
            if (drive.Opening)
            {
                if (started) ResetForRun();
                return;
            }
            var r=drive.run;
            if (!started)
            {
                if (r.StartStation == 0 && r.EndStation == stations.Length - 1) announcements.Enqueue(welcome);
                if (r.StartStation == 0 && r.Target == 0) announcements.Enqueue(stations[0]);
                started = true;
            }
            if (announcementTarget != r.Target)
            {
                announcementTarget = r.Target;
                announced = false;
            }

            if(r.Phase==DoorPhase.Closing && previous!=DoorPhase.Closing)announcements.Enqueue(closing);
            previous=r.Phase;
            float remaining = !announced && r.Served >= 0 && !r.Complete && !r.Missed
                ? r.Remaining : float.PositiveInfinity;
            var approach = remaining >= -RunState.Tolerance && remaining <= AnnouncementDistance ? StationClip : null;
            if (approach)
            {
                voice.clip = approach;
                voice.Play();
                approachStatus = RunState.Names[r.Target] + " 안내방송   ·   " + Mathf.RoundToInt(Mathf.Max(0, remaining)) + " m";
                announced = true;
                SpokenStations++;
            }
            else if (!voice.isPlaying && announcements.Count > 0)
            {
                approachStatus = null;
                voice.clip = announcements.Dequeue();
                if (voice.clip) voice.Play();
            }
            float speed=r.Speed/18;
            float duck=voice.isPlaying?.38f:1;
            ride.volume=Mathf.Lerp(ride.volume,Mathf.Clamp01(speed*3)*(.11f+.18f*speed)*duck,Time.deltaTime*3);
            ride.pitch=Mathf.Lerp(.75f,1.12f,speed);
            rain.volume=atmosphere.RainAmount*(drive.View==0?.22f:.065f)*duck;
        }
    }
}
