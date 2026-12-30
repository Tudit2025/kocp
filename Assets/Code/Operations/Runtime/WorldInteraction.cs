using System;

namespace Kocp.Operations
{
    public enum InteractionOutcome { Idle, Running, Completed, Cancelled, Unavailable, QuizRequired }
    // Authority supplies distance/eligibility checks and an atomic business completion.
    // Quiz-required entrances are explicitly unavailable; no fake successful answer is generated.
    public sealed class WorldInteraction
    {
        readonly Catalog catalog;
        Func<bool> valid,commit;
        RuleRow rule;
        long start,last,duration;
        public InteractionOutcome Outcome {get;private set;}
        public double Progress=>Outcome==InteractionOutcome.Completed?1:duration>0?Math.Min(1,(last-start)/(double)duration):0;
        public WorldInteraction(Catalog catalog){this.catalog=catalog;}
        public bool Begin(int interactionId,long now,Func<bool> eligible,Func<bool> complete,int surveyQuiz=0)
        {
            if(now<0)throw new ArgumentOutOfRangeException(nameof(now));
            if(Outcome==InteractionOutcome.Running)return false;
            rule=catalog.Row("Interaction",interactionId);valid=eligible??throw new ArgumentNullException(nameof(eligible));commit=complete??throw new ArgumentNullException(nameof(complete));
            if(rule.Int("quizId")>0||surveyQuiz>0){Outcome=InteractionOutcome.QuizRequired;return false;}
            if(!valid()){Outcome=InteractionOutcome.Unavailable;return false;}
            start=last=now;duration=(long)(rule.Number("readSec")*1000);Outcome=InteractionOutcome.Running;
            Advance(now,false);return Outcome==InteractionOutcome.Running||Outcome==InteractionOutcome.Completed;
        }
        public void Advance(long now,bool directDamage)
        {
            if(now<last)throw new ArgumentOutOfRangeException(nameof(now));last=now;
            if(Outcome!=InteractionOutcome.Running)return;
            if(!valid()||(directDamage&&rule.Int("breakHit")==1)){Outcome=InteractionOutcome.Cancelled;return;}
            if(now-start<duration)return;
            // Set the terminal state before invoking external business code to prevent reentrancy.
            Outcome=InteractionOutcome.Unavailable;
            if(commit())Outcome=InteractionOutcome.Completed;
        }
        public void Cancel(){if(Outcome==InteractionOutcome.Running)Outcome=InteractionOutcome.Cancelled;}
    }
}
